#!/usr/bin/env bash
# Checks backup sets and restores them, always into new, isolated containers and volumes.
#   restore.sh list [--remote]
#   restore.sh verify <set> [--identity <file>]
#       Checksums and manifest. With the key it also reads everything inside.
#   restore.sh test <set> --identity <file> [--name <name>] [--app-image <image>|none] [--keep]
#       Restores into a new database and a new volume, checks them, and removes them again.
#   restore.sh extract <set> --identity <file> --to <new directory>
#       Decrypts to database.dump and files.tar.gz, for the recovery by hand in BACKUP_AND_RECOVERY.md.
#   restore.sh fetch <set> --to <directory>      copy a set back from the remote repository
#   restore.sh remove <name>                     remove what "test --keep" left behind
#
# <set> is a name from the list or the path of a set. <file> holds the secret age key.
# There is deliberately no command that restores into an existing database or volume.
set -euo pipefail
umask 077
HERE=$(dirname "$(readlink -f "$0")")
. "$HERE/lib.sh"

usage() { sed -n '2,16p' "$HERE/restore.sh" | sed 's/^# \{0,1\}//' >&2; exit 2; }

resolve_set() {
  if [[ $1 == */* ]]; then SET_DIR=$(realpath -m "$1"); else SET_DIR=$SETS_DIR/$1; fi
  SET_ID=${SET_DIR##*/}
}

from_manifest() { jq -r "$1" "$SET_DIR/manifest.json"; }

check_identity() {
  [ -n "$IDENTITY" ] || fail missing-key "This needs the secret key: --identity <file>."
  [ -r "$IDENTITY" ] || fail missing-key "The key file does not exist or cannot be read."
  local file own
  file=$(realpath "$IDENTITY")
  [[ $file != "$(realpath -m "$BACKUP_DIR")"/* && $file != "$SET_DIR"/* ]] ||
    fail unsafe-key "The secret key is stored with the backups. Whoever gets one gets both. Move it away first."
  # A key with a passphrase does not say which one it is without asking; age then finds out.
  if own=$(age-keygen -y "$IDENTITY" 2>/dev/null); then
    from_manifest '.encryption.recipients[]' | grep -qxF "$own" || fail wrong-key "This set was encrypted for another key."
  fi
}

check_set() {
  verify_set "$SET_DIR" || fail damaged-set "The set cannot be used."
}

decrypt() { age -d -i "$IDENTITY" "$SET_DIR/$1"; }

postgres_image() { echo "postgres:$(from_manifest '.database.postgresVersion | split(".")[0]' | grep -E '^[0-9]+$')-alpine"; }

# Reads both archives to the end and compares the files with the inventory of the set.
read_contents() {
  decrypt "$INVENTORY_PART" > "$WORK/inventory" || fail damaged-set "The list of contents cannot be decrypted."
  decrypt "$FILES_PART" | gzip -d | hash_archive | LC_ALL=C sort > "$WORK/archived" || fail damaged-set "The archive of the uploaded files cannot be read."
  { grep '^file' "$WORK/inventory" || true; } | cmp -s - "$WORK/archived" || fail damaged-set "The uploaded files are not those of the inventory."
  decrypt "$DATABASE_PART" | docker run --rm -i --network none --entrypoint pg_restore "$(postgres_image)" -f /dev/null ||
    fail damaged-set "The database dump cannot be read."
}

# ── Restore into a new environment ─────────────────────────────────────────────

check_target() {
  [[ $NAME =~ $RECOVERY_NAME_PATTERN ]] ||
    fail unsafe-target "The name of the new environment must start with 'hospitalms-recovery-' and have only small letters, digits and dashes."
  local kind found
  for kind in container volume network; do
    if [ "$kind" = container ]; then found=$(docker ps -aq --filter "name=$NAME"); else found=$(docker "$kind" ls -q --filter "name=$NAME"); fi
    [ -z "$found" ] ||
      fail unsafe-target "There is already a $kind named $NAME. A restore never writes into something that exists."
  done
}

in_recovered() { docker exec -i "$NAME" "$@"; }
query() { in_recovered psql -qAtX -v ON_ERROR_STOP=1 -F $'\t' -U hospitalms -d hospitalms "$@"; }

passed() { CHECKS=$(jq -c --arg k "$1" --arg v "$2" '. + {($k): $v}' <<<"$CHECKS"); say "  $1: $2"; }

restore_database() {
  local label="hospitalms.recovery=$NAME" image
  image=$(postgres_image)
  POSTGRES_PASSWORD=$(od -An -N24 -tx1 /dev/urandom | tr -d ' \n')
  export POSTGRES_PASSWORD
  CREATED=yes
  # Internal: nothing in this environment can reach the network, and nothing is published.
  docker network create --internal --label "$label" "$NAME" >/dev/null
  docker volume create --label "$label" "$NAME-db" >/dev/null
  docker volume create --label "$label" "$NAME-files" >/dev/null
  docker run -d --name "$NAME" --label "$label" --network "$NAME" -v "$NAME-db:/var/lib/postgresql/data" \
    -e POSTGRES_USER=hospitalms -e POSTGRES_DB=hospitalms -e POSTGRES_PASSWORD "$image" >/dev/null
  local _
  for _ in $(seq 60); do
    # Over TCP: while the image still sets itself up, it only listens on the socket.
    ! in_recovered pg_isready -q -h 127.0.0.1 -U hospitalms || break
    sleep 1
  done
  [ "$(query -c "SELECT count(*) FROM pg_tables WHERE schemaname = 'public'")" = 0 ] || fail restore "The new database did not start empty."
  # One transaction, stopping at the first error. Foreign keys are created last, over all rows,
  # so a row that refers to nothing stops it too.
  decrypt "$DATABASE_PART" | in_recovered pg_restore --no-owner --exit-on-error --single-transaction -U hospitalms -d hospitalms ||
    fail restore "The database could not be restored."
  query -c 'ANALYZE'
  passed database restored
}

restore_files() {
  local image
  image=$(postgres_image)
  decrypt "$FILES_PART" | gzip -d | docker run --rm -i --network none -v "$NAME-files:/data" --entrypoint tar "$image" -C /data -xf - ||
    fail restore "The uploaded files could not be restored."
  docker run --rm --network none -v "$NAME-files:/data:ro" --entrypoint tar "$image" -C /data -cf - . | hash_archive | LC_ALL=C sort > "$WORK/restored-files" ||
    fail restore "The restored files could not be read back."
  { grep '^file' "$WORK/inventory" || true; } | cmp -s - "$WORK/restored-files" || fail contents "The restored files are not those of the inventory."
  passed files "$(wc -l < "$WORK/restored-files") files with the right checksums"
}

check_contents() {
  local schema unchecked
  printf '%s\n' "$COUNT_ROWS" | query | awk -F'\t' '{ printf "table\t%s\t%s\n", $1, $2 }' > "$WORK/restored-tables"
  { grep '^table' "$WORK/inventory" || true; } | cmp -s - "$WORK/restored-tables" || fail contents "The restored tables do not have the rows of the inventory."
  passed rows "$(wc -l < "$WORK/restored-tables") tables, $(awk -F'\t' '{ n += $3 } END { print n + 0 }' "$WORK/restored-tables") rows, as recorded"
  unchecked=$(query -c "SELECT count(*) FROM pg_constraint WHERE contype = 'f' AND NOT convalidated")
  [ "$unchecked" = 0 ] || fail contents "$unchecked foreign keys are not validated."
  passed relationships "$(query -c "SELECT count(*) FROM pg_constraint WHERE contype = 'f'") foreign keys hold"
  schema=$(query -c 'SELECT max("MigrationId") FROM "__EFMigrationsHistory"')
  [ "$schema" = "$(from_manifest .database.schemaVersion)" ] || fail schema "The schema version is not the one in the manifest."
  passed schema "$schema"
}

# The application itself connects, compares its migrations and reads every kind of record.
check_application() {
  local image=$APP_IMAGE code=0 result
  if [ -z "$image" ]; then
    image=none
    if [ -f "$BACKUP_RELEASE_FILE" ]; then image=hospitalms-api:$(head -c 100 "$BACKUP_RELEASE_FILE" | tr -cd 'A-Za-z0-9._-'); fi
  fi
  if [ "$image" = none ] || ! docker image inspect "$image" >/dev/null 2>&1; then
    [ -z "$APP_IMAGE" ] || [ "$APP_IMAGE" = none ] || fail application "There is no image $APP_IMAGE."
    passed application "not checked: no application image"
    return
  fi
  ConnectionStrings__hospitalms="Host=$NAME;Database=hospitalms;Username=hospitalms;Password=$POSTGRES_PASSWORD"
  export ConnectionStrings__hospitalms
  result=$(docker run --rm --network "$NAME" --label "hospitalms.recovery=$NAME" -v "$NAME-files:/data/files:ro" \
    -e ConnectionStrings__hospitalms -e FileStorage__BasePath=/data/files -e Logging__LogLevel__Default=None \
    --entrypoint dotnet "$image" HospitalMS.API.dll --check-database --migrate 2>/dev/null) || code=$?
  result=$(jq -r 'select(.schema) | "\(.schema): \(.recordTypes) kinds of records read, \(.pendingMigrations) migrations to apply"' <<<"$result" 2>/dev/null || true)
  if [ "$code" = 0 ] && [ -n "$result" ]; then passed application "$result"; return; fi
  fail application "The application cannot use the restored database.${result:+ It reports: $result.}"
}

remove_environment() { # name; only what carries this label
  local label="hospitalms.recovery=$1" ids
  ids=$(docker ps -aq --filter "label=$label"); [ -z "$ids" ] || docker rm -f -v $ids >/dev/null
  ids=$(docker volume ls -q --filter "label=$label"); [ -z "$ids" ] || docker volume rm $ids >/dev/null
  ids=$(docker network ls -q --filter "label=$label"); [ -z "$ids" ] || docker network rm $ids >/dev/null
}

finish_test() {
  local code=$? outcome=succeeded why=null
  trap - EXIT INT TERM HUP
  kill_children $$
  [ "$code" = 0 ] || { outcome=failed; why="\"$FAILURE\""; }
  if [ -n "$CREATED" ]; then
    if [ "$code" = 0 ] && [ -n "$KEEP" ]; then
      say "The environment stays. It holds patient data; remove it with: restore.sh remove $NAME"
    else
      remove_environment "$NAME" || say "WARNING: not everything of $NAME could be removed."
    fi
  fi
  rm -rf -- "$WORK"
  local report
  report=$(jq -n --arg set "$SET_ID" --arg s "$STARTED" --arg f "$(now)" --argjson seconds "$SECONDS" --arg o "$outcome" --argjson why "$why" --argjson checks "$CHECKS" \
    '{set: $set, outcome: $o, failure: $why, startedAtUtc: $s, finishedAtUtc: $f, durationSeconds: $seconds, checks: $checks}')
  # A mistake in the command says nothing about the backup.
  case $FAILURE in
    unsafe-target|configuration|missing-key|wrong-key|unsafe-key|interrupted) ;;
    *) if [[ $SET_ID =~ $SET_PATTERN ]]; then write_status last-recovery-check "$(jq 'del(.checks)' <<<"$report")"; fi ;;
  esac
  printf '%s\n' "$report"
  exit "$code"
}

test_restore() {
  STARTED=$(now) SECONDS=0 CREATED="" CHECKS='{}'
  WORK=$(mktemp -d)
  trap finish_test EXIT
  trap 'FAILURE=interrupted; exit 143' INT TERM HUP
  # A wrong target is a mistake in the command and says nothing about the backup, but it is still refused first.
  check_target
  check_set
  passed manifest "complete, with the right checksums"
  check_identity
  decrypt "$INVENTORY_PART" > "$WORK/inventory" || fail damaged-set "The list of contents cannot be decrypted."
  say "Restoring $SET_ID into the new environment $NAME..."
  FAILURE=restore
  restore_database
  restore_files
  FAILURE=contents
  check_contents
  check_application
  say "The set $SET_ID can be restored. It took $SECONDS seconds."
}

# ── Other commands ─────────────────────────────────────────────────────────────

extract() {
  [ -n "$TO" ] || usage
  [ ! -e "$TO" ] || fail unsafe-target "$TO already exists. Name a new directory."
  check_set
  check_identity
  mkdir "$TO"
  { decrypt "$DATABASE_PART" > "$TO/database.dump" && decrypt "$FILES_PART" > "$TO/files.tar.gz"; } ||
    { rm -rf -- "$TO"; fail damaged-set "The set cannot be decrypted."; }
  say "Decrypted to $TO. This is patient data: delete it when you are done."
}

fetch() {
  [ -n "$TO" ] || usage
  has_remote || fail configuration "BACKUP_REMOTE_REPOSITORY is not set."
  [[ $SET_ID =~ $SET_PATTERN ]] || fail configuration "Name a set from: restore.sh list --remote"
  check_remote_config
  [ ! -e "$TO/$SET_ID" ] || fail unsafe-target "$TO/$SET_ID already exists."
  local snapshots snapshot path
  snapshots=$(retry remote_snapshots) || fail remote "The remote repository cannot be read."
  snapshot=$(jq -r --arg t "set=$SET_ID" 'map(select(.tags | index($t))) | last | .id // empty' <<<"$snapshots")
  [ -n "$snapshot" ] || fail remote "The remote repository has no set $SET_ID."
  path=$(jq -r --arg s "$snapshot" '.[] | select(.id == $s).paths[0]' <<<"$snapshots")
  mkdir -p "$TO"
  WORK=$(mktemp -d "$TO/.fetch-XXXXXX")
  trap 'rm -rf -- "$WORK"' EXIT
  retry run_restic restore "$snapshot" --target "$WORK" >/dev/null || fail remote "The set could not be fetched."
  verify_set "$WORK$path" || fail damaged-set "The remote copy is damaged."
  mv -T "$WORK$path" "$TO/$SET_ID"
  say "Fetched and verified: $TO/$SET_ID"
}

main() {
  [ $# -ge 1 ] || usage
  local command=$1 target=""
  shift
  IDENTITY="" NAME=hospitalms-recovery-$(date -u +%Y%m%d%H%M%S) APP_IMAGE="" KEEP="" TO="" REMOTE=""
  while [ $# -gt 0 ]; do
    case $1 in
      --identity|--name|--app-image|--to)
        [ $# -ge 2 ] || usage
        case $1 in --identity) IDENTITY=$2 ;; --name) NAME=$2 ;; --app-image) APP_IMAGE=$2 ;; --to) TO=${2%/} ;; esac
        shift 2 ;;
      --keep) KEEP=yes; shift ;;
      --remote) REMOTE=yes; shift ;;
      -*) usage ;;
      *) [ -z "$target" ] || usage; target=$1; shift ;;
    esac
  done
  need jq sha256sum
  load_config optional
  if [ "$command" = list ]; then
    [ -z "$target" ] || usage
    if [ -z "$REMOTE" ]; then exec bash "$HERE/backup.sh" list; fi
    has_remote || fail configuration "BACKUP_REMOTE_REPOSITORY is not set."
    check_remote_config
    local snapshots
    snapshots=$(retry remote_snapshots) || fail remote "The remote repository cannot be read."
    remote_ids "$snapshots"
    return
  fi
  [ -n "$target" ] || usage
  if [ "$command" = remove ]; then
    [[ $target =~ $RECOVERY_NAME_PATTERN ]] || fail unsafe-target "Only environments named hospitalms-recovery-... can be removed here."
    remove_environment "$target"
    return
  fi
  resolve_set "$target"
  case $command in
    verify)
      check_set
      if [ -n "$IDENTITY" ]; then
        need age age-keygen docker tar gzip
        check_identity
        WORK=$(mktemp -d)
        trap 'rm -rf -- "$WORK"' EXIT
        read_contents
        say "$SET_ID: complete, and everything inside can be read."
      else
        say "$SET_ID: complete, with the right checksums."
      fi ;;
    test) need age age-keygen docker tar gzip od pgrep; test_restore ;;
    extract) need age age-keygen; extract ;;
    fetch) fetch ;;
    *) usage ;;
  esac
}

main "$@"; exit
