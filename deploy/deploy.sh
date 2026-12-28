#!/usr/bin/env bash
# Runs on the server as root, called by .github/workflows/deploy.yml.
#   deploy.sh prepare                      install Docker, check ports, open firewall
#   deploy.sh release <tag> <site> <user>  start the loaded images; gate password on stdin
#
# Output ends up in the GitHub Actions log, which is public for a public
# repository: never print secrets or application logs from here.
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
umask 077

compose() { docker compose -f docker-compose.prod.yml "$@"; }
die() { echo "ERROR: $*" >&2; exit 1; }

prepare() {
  if ! command -v docker >/dev/null; then
    echo "Installing Docker..."
    command -v curl >/dev/null || { apt-get update -q && apt-get install -yq curl; }
    curl -fsSL https://get.docker.com -o get-docker.sh
    sh get-docker.sh
    rm -f get-docker.sh
  fi
  systemctl enable --now docker 2>/dev/null || true
  docker compose version >/dev/null || die "The Docker Compose v2 plugin is missing on this server."

  # Never displace something else that already serves web traffic here.
  if command -v ss >/dev/null && [ -z "$(docker ps -q --filter name='^hospitalms-caddy-1$')" ]; then
    local busy
    busy=$(ss -Hltnp '( sport = :80 or sport = :443 )')
    [ -z "$busy" ] || die "Port 80 or 443 is already used by another program:"$'\n'"$busy"
  fi

  if command -v ufw >/dev/null && [[ "$(ufw status)" == *"Status: active"* ]]; then
    ufw allow 80/tcp; ufw allow 443/tcp
  elif command -v firewall-cmd >/dev/null && firewall-cmd --state >/dev/null 2>&1; then
    firewall-cmd --permanent --add-service=http --add-service=https; firewall-cmd --reload
  fi
}

release() {
  local tag=$1 site=$2 user=$3 password hash previous=""
  IFS= read -r password || true
  [ -n "$password" ] || die "No site password received."

  if [ ! -f .env ]; then
    # The database keeps its first password, so new secrets would lock us out of it.
    ! docker volume inspect hospitalms_postgres-data >/dev/null 2>&1 ||
      die "/opt/hospitalms/.env is missing but a database already exists. Restore .env first."
    printf 'POSTGRES_PASSWORD=%s\nJWT_SECRET=%s\n' "$(openssl rand -hex 24)" "$(openssl rand -hex 48)" > .env
  fi

  hash=$(printf '%s\n' "$password" | docker run --rm -i caddy:2-alpine caddy hash-password)
  printf 'basic_auth {\n\t%s %s\n}\n' "$user" "$hash" > caddy/gate.caddy

  [ ! -f .release ] || previous=$(cat .release)
  export SITE_ADDRESS=$site IMAGE_TAG=$tag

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
  if ! compose up -d --wait --wait-timeout 180; then
    compose ps
    if [ -n "$previous" ] && [ "$previous" != "$tag" ]; then
      echo "Rolling back to $previous..."
      IMAGE_TAG=$previous compose up -d --wait --wait-timeout 180 || true
    fi
    die "Release $tag did not become healthy. On the server, run: docker logs hospitalms-api-1"
  fi
  compose exec -T caddy caddy reload --config /etc/caddy/Caddyfile </dev/null 2>/dev/null ||
    die "Caddy rejected its configuration."
  echo "$tag" > .release

  # Keep this release and the one before it.
  docker images --format '{{.Repository}}:{{.Tag}}' |
    grep -E '^hospitalms-(web|api):' | grep -vE ":($tag|${previous:-$tag})\$" |
    xargs -r docker rmi >/dev/null || true
  compose ps
}

case "${1:-}" in
  prepare) prepare ;;
  release) [ $# -eq 4 ] || die "usage: release <tag> <site> <user>"; release "$2" "$3" "$4" ;;
  *) die "usage: deploy.sh prepare | release <tag> <site> <user>" ;;
esac
