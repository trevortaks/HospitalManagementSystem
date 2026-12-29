# shellcheck shell=bash disable=SC2034,SC2015
# Shared by backup.sh and restore.sh. See BACKUP_AND_RECOVERY.md.
#
# Nothing here may print a key, a password, or anything from the database or the uploaded files:
# the output ends up in the system journal.

readonly SET_PATTERN='^[0-9]{8}T[0-9]{6}Z$'
readonly RECOVERY_NAME_PATTERN='^hospitalms-recovery-[a-z0-9][a-z0-9-]{0,39}$'
readonly DATABASE_PART=database.dump.age FILES_PART=files.tar.gz.age INVENTORY_PART=inventory.txt.age
readonly PARTS=("$DATABASE_PART" "$FILES_PART" "$INVENTORY_PART")

say() { echo "$*" >&2; }

# Why something failed, as one of a few fixed words. Only this word reaches the web application.
FAILURE=unknown
fail() { FAILURE=$1; shift; say "ERROR: $*"; exit 1; }

now() { date -u +%Y-%m-%dT%H:%M:%SZ; }

need() {
  local tool
  for tool in "$@"; do
    command -v "$tool" >/dev/null || fail configuration "'$tool' is not installed. See BACKUP_AND_RECOVERY.md, Setup."
  done
}

# ── Configuration ──────────────────────────────────────────────────────────────

# KEY=VALUE lines. The file is read, never executed.
read_pairs() { # file callback
  local line key value
  while IFS= read -r line || [ -n "$line" ]; do
    line=${line%$'\r'}
    [[ $line =~ ^[[:space:]]*(#|$) ]] && continue
    [[ $line =~ ^([A-Z][A-Z0-9_]*)=(.*)$ ]] || fail configuration "$1 has a line that is not KEY=VALUE."
    key=${BASH_REMATCH[1]} value=${BASH_REMATCH[2]}
    if [[ $value =~ ^\"(.*)\"$ || $value =~ ^\'(.*)\'$ ]]; then value=${BASH_REMATCH[1]}; fi
    "$2" "$key" "$value"
  done < "$1"
}

must_be_private() { # file: others may not read it, and nobody but its owner may change it
  [ -f "$1" ] || fail configuration "$1 does not exist."
  [[ $(stat -Lc %a "$1") =~ ^[0-7]?[0-7]00$ ]] || fail configuration "$1 can be read by others. Run: chmod 600 $1"
}

set_option() {
  case $1 in
    BACKUP_DIR|BACKUP_STATUS_DIR|BACKUP_AGE_RECIPIENTS|BACKUP_SCHEDULE|BACKUP_ON_FAILURE|\
    BACKUP_KEEP_DAILY|BACKUP_KEEP_WEEKLY|BACKUP_KEEP_MONTHLY|BACKUP_MIN_FREE_MB|BACKUP_MAX_AGE_HOURS|\
    BACKUP_POSTGRES_CONTAINER|BACKUP_POSTGRES_USER|BACKUP_POSTGRES_DB|BACKUP_FILES_VOLUME|BACKUP_RELEASE_FILE|\
    BACKUP_REMOTE_REPOSITORY|BACKUP_REMOTE_PASSWORD_FILE|BACKUP_REMOTE_CREDENTIALS_FILE|BACKUP_REMOTE_VERIFY|\
    BACKUP_REMOTE_KEEP_DAILY|BACKUP_REMOTE_KEEP_WEEKLY|BACKUP_REMOTE_KEEP_MONTHLY|BACKUP_REMOTE_ATTEMPTS|BACKUP_REMOTE_ANSWER_SECONDS)
      printf -v "$1" %s "$2" ;;
    *) fail configuration "Unknown setting $1 in $CONFIG_FILE." ;;
  esac
}

is_number() { [[ $2 =~ ^[0-9]{1,6}$ ]] || fail configuration "$1 must be a whole number."; }

load_config() {
  CONFIG_FILE=${BACKUP_CONFIG:-/opt/hospitalms/backup.env}
  BACKUP_DIR=/var/backups/hospitalms
  BACKUP_STATUS_DIR=/var/lib/hospitalms-backup/status
  BACKUP_AGE_RECIPIENTS=""
  BACKUP_SCHEDULE="*-*-* 01:30:00"
  BACKUP_ON_FAILURE=""
  BACKUP_KEEP_DAILY=7 BACKUP_KEEP_WEEKLY=5 BACKUP_KEEP_MONTHLY=12
  BACKUP_MIN_FREE_MB=1024
  BACKUP_MAX_AGE_HOURS=26
  BACKUP_POSTGRES_CONTAINER=hospitalms-postgres-1 BACKUP_POSTGRES_USER=hospitalms BACKUP_POSTGRES_DB=hospitalms
  BACKUP_FILES_VOLUME=hospitalms_uploads
  BACKUP_RELEASE_FILE=/opt/hospitalms/.release
  BACKUP_REMOTE_REPOSITORY="" BACKUP_REMOTE_PASSWORD_FILE="" BACKUP_REMOTE_CREDENTIALS_FILE=""
  BACKUP_REMOTE_VERIFY=full
  BACKUP_REMOTE_KEEP_DAILY="" BACKUP_REMOTE_KEEP_WEEKLY="" BACKUP_REMOTE_KEEP_MONTHLY=""
  BACKUP_REMOTE_ATTEMPTS=3 BACKUP_REMOTE_ANSWER_SECONDS=120

  if [ -f "$CONFIG_FILE" ]; then
    must_be_private "$CONFIG_FILE"
    read_pairs "$CONFIG_FILE" set_option
  elif [ "${1:-}" != optional ]; then
    fail configuration "$CONFIG_FILE does not exist. Copy backup.env.example there and fill it in."
  fi

  local name kind
  for kind in DAILY WEEKLY MONTHLY; do
    name=BACKUP_REMOTE_KEEP_$kind
    [ -n "${!name}" ] || { local same=BACKUP_KEEP_$kind; printf -v "$name" %s "${!same}"; }
  done
  for name in BACKUP_KEEP_DAILY BACKUP_KEEP_WEEKLY BACKUP_KEEP_MONTHLY BACKUP_MIN_FREE_MB BACKUP_MAX_AGE_HOURS \
    BACKUP_REMOTE_KEEP_DAILY BACKUP_REMOTE_KEEP_WEEKLY BACKUP_REMOTE_KEEP_MONTHLY BACKUP_REMOTE_ATTEMPTS BACKUP_REMOTE_ANSWER_SECONDS; do
    is_number "$name" "${!name}"
  done
  [ $((10#$BACKUP_KEEP_DAILY + 10#$BACKUP_KEEP_WEEKLY + 10#$BACKUP_KEEP_MONTHLY)) -gt 0 ] ||
    fail configuration "Keep at least one backup: BACKUP_KEEP_DAILY, _WEEKLY and _MONTHLY are all 0."
  for name in BACKUP_DIR BACKUP_STATUS_DIR; do
    [[ ${!name} == /?* ]] || fail configuration "$name must be an absolute path."
  done
  SETS_DIR=$BACKUP_DIR/sets
}

# ── Status for the System Status page ──────────────────────────────────────────

# Whole files, replaced in one step, so that the application never reads half of one.
write_status() { # name json
  [ -d "$BACKUP_STATUS_DIR" ] && [ -w "$BACKUP_STATUS_DIR" ] || return 0
  local tmp=$BACKUP_STATUS_DIR/.$1.$$
  if printf '%s\n' "$2" > "$tmp" && chmod 644 "$tmp" && mv -f "$tmp" "$BACKUP_STATUS_DIR/$1.json"; then return 0; fi
  rm -f "$tmp"
  say "WARNING: the status for the web application could not be written."
}

# ── Running steps ──────────────────────────────────────────────────────────────

# bash only handles a signal between two commands, or while it waits. So long steps run in the
# background, and stopping a backup does not take until the dump is finished.
step() { "$@" & wait "$!"; }

kill_children() { # pid
  local child
  for child in $(pgrep -P "$1" 2>/dev/null); do
    kill_children "$child"
    kill "$child" 2>/dev/null || true
  done
}

# ── What a set contains ────────────────────────────────────────────────────────

# One line for each file in the tar archive on stdin: its checksum and its name.
hash_archive() {
  local code=0
  tar -xf - --to-command="bash '$HERE/hash-entry.sh'" || code=$?
  cat >/dev/null # what follows the last entry, so that the writer is not cut off
  return "$code"
}

# The number of rows of each table, in the transaction psql is in.
# shellcheck disable=SC2016
readonly COUNT_ROWS='SELECT format($$SELECT %L, count(*) FROM %I.%I$$, tablename, schemaname, tablename)
  FROM pg_tables WHERE schemaname = $$public$$ ORDER BY tablename COLLATE "C" \gexec'

sha256_of() { sha256sum < "$1" | cut -d' ' -f1; }

list_sets() { # complete sets, newest first
  local dir
  [ -d "$SETS_DIR" ] || return 0
  for dir in "$SETS_DIR"/*/; do
    dir=${dir%/}
    if [[ ${dir##*/} =~ $SET_PATTERN ]] && [ -f "$dir/manifest.json" ] && [ ! -L "$dir" ]; then echo "${dir##*/}"; fi
  done | sort -r
}

# Checks a set without any key. Prints what is wrong and returns 1.
verify_set() { # directory
  local dir=$1 id=${1##*/} part expected size
  [[ $id =~ $SET_PATTERN ]] || { say "'$id' is not the name of a backup set."; return 1; }
  [ -d "$dir" ] && [ ! -L "$dir" ] || { say "There is no backup set $id."; return 1; }
  [ -f "$dir/manifest.json" ] && [ -f "$dir/manifest.sha256" ] || { say "$id: the manifest is missing."; return 1; }
  [ "$(sha256_of "$dir/manifest.json")" = "$(cat "$dir/manifest.sha256")" ] || { say "$id: the manifest is damaged."; return 1; }
  # shellcheck disable=SC2016
  jq -e --arg id "$id" '.format == 1 and .id == $id and (.createdAtUtc | type) == "string"
      and (.database.schemaVersion | type) == "string" and (.database.postgresVersion | type) == "string"
      and ([.parts[].name] | sort) == ($ARGS.positional | sort)
      and all(.parts[]; (.sizeBytes | type) == "number" and (.sha256 | test("^[0-9a-f]{64}$")))' \
    "$dir/manifest.json" --args "${PARTS[@]}" >/dev/null 2>&1 || { say "$id: the manifest is not valid."; return 1; }
  for part in "${PARTS[@]}"; do
    [ -f "$dir/$part" ] && [ ! -L "$dir/$part" ] || { say "$id: $part is missing."; return 1; }
    size=$(jq -r --arg n "$part" '.parts[] | select(.name == $n).sizeBytes' "$dir/manifest.json")
    expected=$(jq -r --arg n "$part" '.parts[] | select(.name == $n).sha256' "$dir/manifest.json")
    [ "$(stat -c %s "$dir/$part")" = "$size" ] || { say "$id: $part does not have the recorded size."; return 1; }
    [ "$(sha256_of "$dir/$part")" = "$expected" ] || { say "$id: $part is damaged: its checksum is wrong."; return 1; }
  done
}

# ── Remote copies (restic) ─────────────────────────────────────────────────────

has_remote() { [ -n "$BACKUP_REMOTE_REPOSITORY" ]; }

check_remote_config() {
  need restic
  # The sets are encrypted twice, but credentials would travel in the clear.
  if [[ $BACKUP_REMOTE_REPOSITORY =~ ^(s3|rest):http://(.*)$ ]]; then
    [[ ${BASH_REMATCH[2]##*@} =~ ^(localhost|127\.0\.0\.1)[:/] ]] || fail configuration "The remote repository must use https."
  fi
  [[ ! $BACKUP_REMOTE_REPOSITORY =~ ://[^/]*:[^/]*@ ]] ||
    fail configuration "Put the user name and password of the remote repository in BACKUP_REMOTE_CREDENTIALS_FILE, not in its address."
  [[ $BACKUP_REMOTE_VERIFY =~ ^(full|manifest)$ ]] || fail configuration "BACKUP_REMOTE_VERIFY must be 'full' or 'manifest'."
  [ -n "$BACKUP_REMOTE_PASSWORD_FILE" ] || fail configuration "BACKUP_REMOTE_PASSWORD_FILE is not set."
  must_be_private "$BACKUP_REMOTE_PASSWORD_FILE"
  [ -z "$BACKUP_REMOTE_CREDENTIALS_FILE" ] || must_be_private "$BACKUP_REMOTE_CREDENTIALS_FILE"
  local dir
  dir=$(realpath -m "$BACKUP_DIR")
  [[ $(realpath -m "$BACKUP_REMOTE_PASSWORD_FILE") != "$dir"/* ]] ||
    fail configuration "Keep the password of the remote repository outside $BACKUP_DIR."
}

export_credential() {
  case $1 in
    AWS_*|B2_*|AZURE_*|GOOGLE_*|OS_*|ST_*|RESTIC_REST_*) export "$1=$2" ;;
    *) fail configuration "$1 is not a credential restic knows." ;;
  esac
}

run_restic() ( # in a subshell, so that nothing else sees the credentials
  [ -z "$BACKUP_REMOTE_CREDENTIALS_FILE" ] || read_pairs "$BACKUP_REMOTE_CREDENTIALS_FILE" export_credential
  export RESTIC_REPOSITORY=$BACKUP_REMOTE_REPOSITORY RESTIC_PASSWORD_FILE=$BACKUP_REMOTE_PASSWORD_FILE
  export RESTIC_PROGRESS_FPS=0 TZ=UTC
  exec ${RESTIC_LIMIT:+timeout "$RESTIC_LIMIT"} restic --quiet "$@"
)

retry() {
  local attempt=1
  until "$@"; do
    [ "$attempt" -lt "$BACKUP_REMOTE_ATTEMPTS" ] || return 1
    say "The remote storage did not answer as expected (attempt $attempt of $BACKUP_REMOTE_ATTEMPTS). Trying again."
    sleep $((attempt * attempt * ${BACKUP_RETRY_SECONDS:-15}))
    attempt=$((attempt + 1))
  done
}

# Snapshots are named by a tag, set=<id>, because the path differs between machines.
# With a limit: from version 0.17 restic itself goes on asking for 15 minutes when nobody answers.
remote_snapshots() { RESTIC_LIMIT=$BACKUP_REMOTE_ANSWER_SECONDS run_restic snapshots --json --tag hospitalms-backup; }

remote_ids() { # snapshots as JSON; newest first
  jq -r '.[].tags[]? | select(startswith("set=")) | .[4:]' <<<"$1" | grep -E "$SET_PATTERN" | sort -ru || true
}
