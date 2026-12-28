#!/usr/bin/env bash
# Runs on the server as root, called by .github/workflows/deploy.yml.
#   deploy.sh prepare <site>               check nginx and DNS, install what is missing
#   deploy.sh release <tag> <site> <user>  start the loaded images; gate password on stdin
#
# Output ends up in the GitHub Actions log, which is public for a public
# repository: never print secrets or application logs from here.
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
umask 077

compose() { docker compose -f docker-compose.prod.yml "$@"; }
die() { echo "ERROR: $*" >&2; exit 1; }

# The server's own nginx also serves other sites. We only ever write these two files.
SITE_CONF=/etc/nginx/conf.d/hospitalms.conf
GATE_FILE=/etc/nginx/hospitalms.htpasswd
ACME_ROOT=/var/www/hospitalms-acme

# Cloudflare's addresses, from https://www.cloudflare.com/ips/. Visitors through a range missing
# here still reach the site, but share one sign-in limit.
CLOUDFLARE_RANGES="
  173.245.48.0/20 103.21.244.0/22 103.22.200.0/22 103.31.4.0/22 141.101.64.0/18
  108.162.192.0/18 190.93.240.0/20 188.114.96.0/20 197.234.240.0/22 198.41.128.0/17
  162.158.0.0/15 104.16.0.0/13 104.24.0.0/14 172.64.0.0/13 131.0.72.0/22
  2400:cb00::/32 2606:4700::/32 2803:f800::/32 2405:b500::/32 2405:8100::/32
  2a06:98c0::/29 2c0f:f248::/32"

prepare() {
  local site=$1 config
  command -v nginx >/dev/null || die "nginx is not installed on this server."
  config=$(nginx -T 2>/dev/null) || die "The server's nginx configuration already has errors; run: nginx -t"
  grep -E '^[[:space:]]*include[[:space:]]+/etc/nginx/conf\.d/\*\.conf;' <<<"$config" >/dev/null ||
    die "nginx does not load /etc/nginx/conf.d/*.conf."
  # Another site must not already use this name.
  awk -v own="$SITE_CONF:" -v site="$site" '
    /^# configuration file / { file = $4 }
    /^[[:space:]]*#/ || file == own { next }
    {
      gsub(/[{};]/, " & ")
      for (i = 1; i <= NF; i++) {
        if ($i == "server_name") names = 1
        else if ($i == ";") names = 0
        else if (names && $i == site) found = 1
      }
    }
    END { exit found }' <<<"$config" || die "Another nginx site already uses $site."
  getent ahostsv4 "$site" >/dev/null ||
    die "$site has no DNS record yet. Add an A record for it that points to this server, then run the deploy again."

  command -v certbot >/dev/null || { apt-get update -q; DEBIAN_FRONTEND=noninteractive apt-get install -yq certbot; }
  if ! command -v docker >/dev/null; then
    echo "Installing Docker..."
    command -v curl >/dev/null || { apt-get update -q && apt-get install -yq curl; }
    curl -fsSL https://get.docker.com -o get-docker.sh
    sh get-docker.sh
    rm -f get-docker.sh
  fi
  systemctl enable --now docker 2>/dev/null || true
  docker compose version >/dev/null || die "The Docker Compose v2 plugin is missing on this server."
}

write_site_http() {
  cat <<EOF
# Written by /opt/hospitalms/deploy.sh; changes here are overwritten on deploy.
server {
    listen 80;
    server_name $1;
    location ^~ /.well-known/acme-challenge/ { root $ACME_ROOT; }
    location / { return 301 https://\$host\$request_uri; }
}
EOF
}

# True once the first Admin account exists. Any doubt counts as no.
admin_exists() {
  [ "$(docker exec hospitalms-postgres-1 psql -U hospitalms -d hospitalms -tAc \
    "SELECT EXISTS (SELECT 1 FROM \"Users\" WHERE \"Role\" = 'Admin')" 2>/dev/null)" = t ]
}

# Unless the second argument is "open", the browser asks for a password before showing anything.
write_site_https() {
  local gate=""
  [ "$2" = open ] || gate="auth_basic \"HospitalMS\"; auth_basic_user_file $GATE_FILE;"
  cat <<EOF

server {
    listen 443 ssl;
    server_name $1;
    ssl_certificate /etc/letsencrypt/live/$1/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/$1/privkey.pem;
    client_max_body_size 30m;

    # The site is behind Cloudflare, which names the visitor in this header. Only Cloudflare is
    # believed; from anyone else \$remote_addr stays the address that connected.
$(printf '    set_real_ip_from %s;\n' $CLOUDFLARE_RANGES)
    real_ip_header CF-Connecting-IP;

    $gate

    location / {
        proxy_pass http://127.0.0.1:15001;
        proxy_http_version 1.1;
        proxy_set_header Host \$host;
        proxy_set_header X-Forwarded-For \$remote_addr;
        proxy_set_header X-Forwarded-Proto \$scheme;
        proxy_set_header Authorization "";
    }

    # Doctors' calendar feeds. Outlook and Google cannot answer the password prompt;
    # the secret in the address is the key, so it is kept out of the access log.
    location ~ "^/calendar-feeds/[A-Za-z0-9_-]{43}\.ics\$" {
        auth_basic off;
        access_log off;
        proxy_pass http://127.0.0.1:15001;
        proxy_http_version 1.1;
        proxy_set_header Host \$host;
        proxy_set_header X-Forwarded-For \$remote_addr;
        proxy_set_header X-Forwarded-Proto \$scheme;
        proxy_set_header Authorization "";
    }
}
EOF
}

# Install the site file from stdin. If nginx rejects it, restore what was there,
# so the server's other sites are never affected.
install_site() {
  local old=""
  [ ! -f "$SITE_CONF" ] || old=$(cat "$SITE_CONF")
  cat > "$SITE_CONF"
  if ! nginx -t 2>/dev/null; then
    nginx -t 2>&1 | tail -5 || true
    if [ -n "$old" ]; then printf '%s\n' "$old" > "$SITE_CONF"; else rm -f "$SITE_CONF"; fi
    die "nginx rejected the new site file; it was undone and nginx was not reloaded."
  fi
  nginx -s reload
}

configure_nginx() {
  local site=$1 user=$2 password=$3 hash config worker access=gated
  hash=$(printf '%s\n' "$password" | openssl passwd -6 -stdin)
  config=$(nginx -T 2>/dev/null) || die "The server's nginx configuration has errors; run: nginx -t"
  worker=$(awk '$1 == "user" && !n++ { sub(/;$/, "", $2); print $2 }' <<<"$config")
  printf '%s:%s\n' "$user" "$hash" > "$GATE_FILE"
  chown "root:$(id -gn "${worker:-nobody}")" "$GATE_FILE"
  chmod 640 "$GATE_FILE"

  if [ ! -f "/etc/letsencrypt/live/$site/fullchain.pem" ]; then
    install -d -m 755 "$ACME_ROOT"
    write_site_http "$site" | install_site
    sleep 2
    certbot certonly --webroot -w "$ACME_ROOT" -d "$site" --non-interactive --agree-tos \
      --register-unsafely-without-email --deploy-hook "nginx -s reload" </dev/null ||
      die "No HTTPS certificate for $site. Check that its DNS A record points to this server."
  fi
  # The first Admin account is created at /auth/register, which asks for the site password too.
  # The site only opens to everyone once that account exists.
  if admin_exists; then
    access=open
    echo "The site is open to everyone."
  else
    echo "No Admin account yet: the browser password prompt stays on."
  fi
  { write_site_http "$site"; write_site_https "$site" "$access"; } | install_site
}

release() {
  local tag=$1 site=$2 user=$3 password previous=""
  IFS= read -r password || true
  [ -n "$password" ] || die "No site password received."

  if [ ! -f .env ]; then
    # The database keeps its first password, so new secrets would lock us out of it.
    ! docker volume inspect hospitalms_postgres-data >/dev/null 2>&1 ||
      die "/opt/hospitalms/.env is missing but a database already exists. Restore .env first."
    printf 'POSTGRES_PASSWORD=%s\nJWT_SECRET=%s\n' "$(openssl rand -hex 24)" "$(openssl rand -hex 48)" > .env
  fi

  [ ! -f .release ] || previous=$(cat .release)
  export SITE_ADDRESS=$site IMAGE_TAG=$tag
  # The API asks for this password again before it creates the first Admin account.
  export SETUP_TOKEN=$password

  if [ -n "$(docker ps -q --filter name='^hospitalms-postgres-1$')" ]; then
    echo "Backing up the database..."
    mkdir -p backups
    local file
    file=backups/$(date -u +%Y%m%dT%H%M%SZ).sql.gz
    docker exec hospitalms-postgres-1 pg_dump -U hospitalms hospitalms | gzip > "$file.tmp"
    mv "$file.tmp" "$file"
    printf '%s\n' backups/*.sql.gz | sort -r | tail -n +8 | xargs -r rm --
  fi

  echo "Starting release $tag..."
  if ! compose up -d --remove-orphans --wait --wait-timeout 180; then
    compose ps
    if [ -n "$previous" ] && [ "$previous" != "$tag" ]; then
      echo "Rolling back to $previous..."
      IMAGE_TAG=$previous compose up -d --remove-orphans --wait --wait-timeout 180 || true
    fi
    die "Release $tag did not become healthy. On the server, run: docker logs hospitalms-api-1"
  fi
  echo "$tag" > .release
  configure_nginx "$site" "$user" "$password"

  # Keep this release and the one before it.
  docker images --format '{{.Repository}}:{{.Tag}}' |
    grep -E '^hospitalms-(web|api):' | grep -vE ":($tag|${previous:-$tag})\$" |
    xargs -r docker rmi >/dev/null || true
  compose ps
}

case "${1:-}" in
  prepare) [ $# -eq 2 ] || die "usage: prepare <site>"; prepare "$2" ;;
  release) [ $# -eq 4 ] || die "usage: release <tag> <site> <user>"; release "$2" "$3" "$4" ;;
  *) die "usage: deploy.sh prepare <site> | release <tag> <site> <user>" ;;
esac
