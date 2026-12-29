#!/usr/bin/env bash
# Makes encrypted backup sets of the database and the uploaded files, apart from any deploy.
#   backup.sh run             make a set, verify it, copy it off the server if configured, remove expired sets
#   backup.sh send            only send what is missing off the server, for example after an outage
#   backup.sh list            the sets on this server
#   backup.sh check-config    say whether the settings can work; changes nothing
#   backup.sh remote-init     create the remote repository; once, by hand
#   backup.sh remote-check    read back and check everything in the remote repository
#   backup.sh install         run on BACKUP_SCHEDULE from now on (systemd)
#   backup.sh uninstall       stop doing that; sets stay
#
# Settings: /opt/hospitalms/backup.env, or the file named by BACKUP_CONFIG. See BACKUP_AND_RECOVERY.md.
# Exit codes: 0 done, 1 failed, 2 wrong use, 3 the set is good but its remote copy failed, 75 another run is active.
set -euo pipefail
umask 077
HERE=$(dirname "$(readlink -f "$0")")
. "$HERE/lib.sh"

UNITS=/etc/systemd/system

recipient_args() {
  local r
  AGE_ARGS=()
  for r in ${BACKUP_AGE_RECIPIENTS//,/ }; do
    [[ $r != AGE-SECRET-KEY-* ]] || fail configuration "BACKUP_AGE_RECIPIENTS holds a secret key. Only the public key (age1...) belongs on this server."
    [[ $r =~ ^age1[a-z0-9]+$ ]] || fail configuration "BACKUP_AGE_RECIPIENTS must be public keys that start with age1."
    AGE_ARGS+=(-r "$r")
  done
  [ ${#AGE_ARGS[@]} -gt 0 ] || fail configuration "BACKUP_AGE_RECIPIENTS is empty. Backups are always encrypted; see BACKUP_AND_RECOVERY.md, Setup."
}

check_config() {
  need age docker jq tar gzip flock sha256sum pgrep
  recipient_args
  if has_remote; then check_remote_config; fi
}

# ── One set ────────────────────────────────────────────────────────────────────

in_postgres() { docker exec -i "$BACKUP_POSTGRES_CONTAINER" "$@"; }
psql_args=(-qAtX -v ON_ERROR_STOP=1)

# Keeps one transaction open, so that the dump and the row counts see the same moment.
open_snapshot() {
  coproc SNAPSHOT { in_postgres psql -U "$BACKUP_POSTGRES_USER" -d "$BACKUP_POSTGRES_DB" "${psql_args[@]}" -F $'\t' 2>/dev/null 9>&-; }
  SNAPSHOT_OUT=${SNAPSHOT[0]} SNAPSHOT_IN=${SNAPSHOT[1]}
  ask 'BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY; SET LOCAL lock_timeout = 60000; SELECT pg_export_snapshot();'
  SNAPSHOT_ID=$ANSWER
  [[ $SNAPSHOT_ID =~ ^[0-9A-F-]+$ ]] || fail database "The database did not answer. Is $BACKUP_POSTGRES_CONTAINER running?"
}

ask() { # sql; the lines of the answer in ANSWER
  local line
  ANSWER=""
  { printf '%s\n\\echo --end--\n' "$1" >&"$SNAPSHOT_IN"; } 2>/dev/null || fail database "The database closed the connection."
  while IFS= read -r -t 600 line <&"$SNAPSHOT_OUT"; do
    [ "$line" != --end-- ] || return 0
    ANSWER+=${ANSWER:+$'\n'}$line
  done
  fail database "The database did not answer."
}

encrypt_to() { # file: encrypts stdin, and compares what was sent with what is on the disk afterwards
  local sent
  sent=$(age "${AGE_ARGS[@]}" | tee "$1" | sha256sum | cut -d' ' -f1) || return 1
  sync "$1" && [ "$(sha256_of "$1")" = "$sent" ]
}

# pg_restore reads the whole dump on the way, because afterwards nobody here can decrypt it.
dump_database() { # directory
  mkfifo "$1/.dump"
  in_postgres pg_restore -f /dev/null < "$1/.dump" & local check=$!
  in_postgres pg_dump -U "$BACKUP_POSTGRES_USER" -d "$BACKUP_POSTGRES_DB" -Fc --snapshot="$SNAPSHOT_ID" --lock-wait-timeout=60s |
    tee "$1/.dump" | encrypt_to "$1/$DATABASE_PART" || { kill "$check" 2>/dev/null; return 1; }
  wait "$check" || return 1
  rm "$1/.dump"
}

in_files_volume() { docker run --rm --network none -v "$BACKUP_FILES_VOLUME:/data:ro" --entrypoint "$1" "$POSTGRES_IMAGE" "${@:2}"; }

archive_files() { # directory; the checksums are of what went into the archive
  mkfifo "$1/.files"
  hash_archive < "$1/.files" > "$1/.checksums" & local check=$!
  in_files_volume tar -C /data -cf - . | tee "$1/.files" | gzip | encrypt_to "$1/$FILES_PART" || { kill "$check" 2>/dev/null; return 1; }
  wait "$check" || return 1
  rm "$1/.files"
}

free_bytes() { df --output=avail -B1 "$BACKUP_DIR" | tail -1 | tr -d ' '; }

check_space() {
  local database files previous needed free
  database=$(in_postgres psql -U "$BACKUP_POSTGRES_USER" -d "$BACKUP_POSTGRES_DB" "${psql_args[@]}" -c 'SELECT pg_database_size(current_database())') ||
    fail database "The size of the database could not be read."
  files=$(in_files_volume du -sk /data | cut -f1) || fail files "The uploaded files could not be read."
  needed=$((database + files * 1024))
  # What the last set took is a better guess, because a dump is compressed and has no indexes.
  previous=$(list_sets | head -1)
  [ -z "$previous" ] || needed=$(($(du -sb "$SETS_DIR/$previous" | cut -f1) * 3 / 2))
  needed=$((needed + 10#$BACKUP_MIN_FREE_MB * 1024 * 1024))
  free=$(free_bytes)
  [ "$free" -ge "$needed" ] ||
    fail disk-space "Not enough space in $BACKUP_DIR: $((free / 1048576)) MB free, about $((needed / 1048576)) MB needed. No backup was removed."
}

write_manifest() { # directory id started
  local part parts='[]' version=unknown
  [ ! -f "$BACKUP_RELEASE_FILE" ] || version=$(head -c 100 "$BACKUP_RELEASE_FILE" | tr -cd 'A-Za-z0-9._-')
  # shellcheck disable=SC2153
  for part in "${PARTS[@]}"; do
    parts=$(jq -c --arg n "$part" --arg h "$(sha256_of "$1/$part")" --argjson s "$(stat -c %s "$1/$part")" \
      '. + [{name: $n, sizeBytes: $s, sha256: $h}]' <<<"$parts")
  done
  jq -n --arg id "$2" --arg started "$3" --arg finished "$(now)" --arg version "$version" --arg schema "$SCHEMA_VERSION" \
    --argjson migrations "$MIGRATIONS" --arg pg "$POSTGRES_VERSION" --argjson files "$FILE_COUNT" --argjson parts "$parts" \
    --arg recipients "${BACKUP_AGE_RECIPIENTS//,/ }" '{
      format: 1, id: $id, createdAtUtc: $started, finishedAtUtc: $finished, applicationVersion: $version,
      database: {postgresVersion: $pg, schemaVersion: $schema, migrations: $migrations},
      files: {count: $files},
      encryption: {tool: "age", recipients: ($recipients | split(" ") | map(select(. != "")))},
      parts: $parts}' > "$1/manifest.json"
  sha256_of "$1/manifest.json" > "$1/manifest.sha256"
}

make_set() { # id
  local id=$1 dir=$BACKUP_DIR/.incomplete-$1 started
  started=$(now)
  mkdir "$dir"
  INCOMPLETE=$dir

  FAILURE=database
  open_snapshot
  ask 'SHOW server_version;'; POSTGRES_VERSION=${ANSWER%% *}
  ask 'SELECT count(*), max("MigrationId") FROM "__EFMigrationsHistory";'
  MIGRATIONS=${ANSWER%%$'\t'*} SCHEMA_VERSION=${ANSWER##*$'\t'}
  [[ $MIGRATIONS =~ ^[1-9][0-9]*$ ]] || fail database "The database has no migration history, so this is not a HospitalMS database."
  ask "$COUNT_ROWS"
  awk -F'\t' '{ printf "table\t%s\t%s\n", $1, $2 }' <<<"$ANSWER" > "$dir/.inventory"
  say "Dumping the database..."
  step dump_database "$dir" || fail database "The database could not be dumped completely."
  # After this the database may forget the moment of the snapshot.
  exec {SNAPSHOT_IN}>&-

  # After the database: a file that a row names is then on the disk already.
  FAILURE=files
  say "Archiving the uploaded files..."
  step archive_files "$dir" || fail files "The uploaded files could not be archived completely."
  LC_ALL=C sort "$dir/.checksums" >> "$dir/.inventory"
  FILE_COUNT=$(wc -l < "$dir/.checksums")

  FAILURE=encryption
  encrypt_to "$dir/$INVENTORY_PART" < "$dir/.inventory" || fail encryption "The list of contents could not be written."
  rm "$dir/.inventory" "$dir/.checksums"

  FAILURE=integrity
  write_manifest "$dir" "$id" "$started"
  sync -f "$dir"
  mkdir -p "$SETS_DIR"
  mv -T "$dir" "$SETS_DIR/$id"
  INCOMPLETE=""
  sync -f "$SETS_DIR"
  verify_set "$SETS_DIR/$id" || {
    # Out of the list, so that it neither counts as a backup nor pushes out a good one.
    mv -T "$SETS_DIR/$id" "$BACKUP_DIR/.damaged-$id"
    fail integrity "The new set is damaged; it is in $BACKUP_DIR/.damaged-$id. The older ones were kept."
  }
}

# ── Expiry ─────────────────────────────────────────────────────────────────────

# Of the newest days, weeks and months that have a set, the newest set of each is kept.
expired_sets() { # keep-daily keep-weekly keep-monthly; ids on stdin, newest first
  local id date unit period keep first=yes
  local -A left=([%Y%m%d]=$1 [%G-%V]=$2 [%Y%m]=$3) seen=()
  while read -r id; do
    keep=$first first=""
    date=${id:0:8}
    for unit in %Y%m%d %G-%V %Y%m; do
      period=$unit:$(date -u -d "$date" "+$unit")
      if [ -z "${seen[$period]:-}" ] && [ "${left[$unit]}" -gt 0 ]; then
        seen[$period]=1 left[$unit]=$((left[$unit] - 1)) keep=yes
      fi
    done
    [ -n "$keep" ] || echo "$id"
  done
}

remove_expired() {
  local id
  list_sets | expired_sets "$((10#$BACKUP_KEEP_DAILY))" "$((10#$BACKUP_KEEP_WEEKLY))" "$((10#$BACKUP_KEEP_MONTHLY))" | while read -r id; do
    [[ $id =~ $SET_PATTERN ]] || continue
    rm -rf -- "${SETS_DIR:?}/$id"
    say "Removed the expired set $id."
  done
}

# ── Off the server ─────────────────────────────────────────────────────────────

remote_status() { # outcome failure set
  local previous='null'
  [ ! -f "$BACKUP_STATUS_DIR/remote.json" ] || previous=$(jq -c '.lastSuccess // null' "$BACKUP_STATUS_DIR/remote.json" 2>/dev/null) || previous=null
  write_status remote "$(jq -n --arg o "$1" --arg f "$2" --arg s "$3" --arg at "$(now)" --argjson last "$previous" '{
    configured: true, outcome: $o, failure: (if $f == "" then null else $f end), attemptedAtUtc: $at,
    lastSuccess: (if $o == "succeeded" then {set: $s, finishedAtUtc: $at} else $last end)}')"
}

upload_set() { # id
  local id=$1
  run_restic backup --host hospitalms --tag "hospitalms-backup,set=$id" \
    --time "${id:0:4}-${id:4:2}-${id:6:2} ${id:9:2}:${id:11:2}:${id:13:2}" "$SETS_DIR/$id" >/dev/null
}

# Reads the copy back. "full" downloads all of it and compares it with the manifest.
read_back() { # id snapshots
  local id=$1 snapshot path part expected
  snapshot=$(jq -r --arg t "set=$id" 'map(select(.tags | index($t))) | last | .id // empty' <<<"$2")
  [ -n "$snapshot" ] || return 1
  path=$(jq -r --arg s "$snapshot" '.[] | select(.id == $s).paths[0]' <<<"$2")
  run_restic dump "$snapshot" "$path/manifest.json" | cmp -s - "$SETS_DIR/$id/manifest.json" || return 1
  [ "$BACKUP_REMOTE_VERIFY" = full ] || return 0
  for part in "${PARTS[@]}"; do
    expected=$(jq -r --arg n "$part" '.parts[] | select(.name == $n).sha256' "$SETS_DIR/$id/manifest.json")
    [ "$(run_restic dump "$snapshot" "$path/$part" | sha256sum | cut -d' ' -f1)" = "$expected" ] || return 1
  done
}

copy_off_server() {
  local id newest snapshots
  snapshots=$(retry remote_snapshots) || return 1
  newest=$(remote_ids "$snapshots" | head -1)
  # Also what an earlier run could not send.
  for id in $(list_sets | sort); do
    [[ $id > $newest ]] || continue
    say "Sending $id to the remote repository..."
    retry upload_set "$id" || return 1
    snapshots=$(retry remote_snapshots) || return 1
    retry read_back "$id" "$snapshots" || { say "The remote copy of $id could not be read back."; return 1; }
  done
  # Only after the new copy was read back.
  retry run_restic forget --tag hospitalms-backup --group-by host --prune \
    --keep-last 1 --keep-daily "$BACKUP_REMOTE_KEEP_DAILY" --keep-weekly "$BACKUP_REMOTE_KEEP_WEEKLY" --keep-monthly "$BACKUP_REMOTE_KEEP_MONTHLY" >/dev/null ||
    say "WARNING: expired remote copies could not be removed."
}

# ── Commands ───────────────────────────────────────────────────────────────────

finish_run() { # on every exit of "run"
  local code=$?
  trap - EXIT INT TERM HUP PIPE
  kill_children $$
  if [ -n "${INCOMPLETE:-}" ]; then rm -rf -- "$INCOMPLETE"; fi
  # The status first, then the lock, which steps that are still ending would otherwise hold.
  if [ "$code" -ne 0 ] && [ "$code" -ne 3 ]; then
    write_status last-attempt "$(jq -n --arg s "$RUN_STARTED" --arg f "$(now)" --arg w "$FAILURE" \
      '{outcome: "failed", failure: $w, startedAtUtc: $s, finishedAtUtc: $f}')"
    say "BACKUP FAILED ($FAILURE). Existing backups were not touched."
  fi
  flock -u 9
  if [ "$code" -ne 0 ] && [ -n "$BACKUP_ON_FAILURE" ]; then
    "$BACKUP_ON_FAILURE" "$([ "$code" = 3 ] && echo remote || echo "$FAILURE")" || say "WARNING: BACKUP_ON_FAILURE did not work."
  fi
  exit "$code"
}

write_storage_status() {
  write_status settings "$(jq -n --argjson age "$((10#$BACKUP_MAX_AGE_HOURS))" --argjson remote "$(has_remote && echo true || echo false)" \
    --argjson free "$(free_bytes)" --argjson total "$(df --output=size -B1 "$BACKUP_DIR" | tail -1)" --argjson sets "$(list_sets | wc -l)" --arg at "$(now)" \
    '{maxAgeHours: $age, remoteConfigured: $remote, sets: $sets, storage: {freeBytes: $free, totalBytes: $total, checkedAtUtc: $at}}')"
}

run() {
  # Before anything is reported: a second run must not overwrite the status of the first.
  take_lock

  RUN_STARTED=$(now) INCOMPLETE=""
  # Others may pass through, to read the status; it holds no secrets.
  (umask 022; mkdir -p "$BACKUP_STATUS_DIR") 2>/dev/null || say "WARNING: $BACKUP_STATUS_DIR cannot be created."
  trap finish_run EXIT
  trap 'FAILURE=interrupted; exit 143' INT TERM HUP
  trap 'exit 1' PIPE
  write_status last-attempt "$(jq -n --arg s "$RUN_STARTED" '{outcome: "running", startedAtUtc: $s}')"

  FAILURE=configuration
  check_config
  # Left behind by a run that was killed or a machine that lost power. The lock says none is active.
  find "$BACKUP_DIR" -mindepth 1 -maxdepth 1 -type d -name '.incomplete-*' -exec rm -rf -- {} +
  POSTGRES_IMAGE=$(docker inspect -f '{{.Config.Image}}' "$BACKUP_POSTGRES_CONTAINER" 2>/dev/null) ||
    fail database "The container $BACKUP_POSTGRES_CONTAINER does not exist."
  # "docker run" would create a missing volume and back up nothing.
  docker volume inspect "$BACKUP_FILES_VOLUME" >/dev/null 2>&1 || fail files "The volume $BACKUP_FILES_VOLUME does not exist."
  check_space

  local id
  id=$(date -u +%Y%m%dT%H%M%SZ)
  make_set "$id"
  write_status last-success "$(jq --arg s "$RUN_STARTED" '{set: .id, startedAtUtc: $s, finishedAtUtc, applicationVersion,
    schemaVersion: .database.schemaVersion, fileCount: .files.count, sizeBytes: ([.parts[].sizeBytes] | add)}' "$SETS_DIR/$id/manifest.json")"
  write_status last-attempt "$(jq -n --arg s "$RUN_STARTED" --arg f "$(now)" '{outcome: "succeeded", startedAtUtc: $s, finishedAtUtc: $f}')"
  say "The set $id is complete and verified."
  remove_expired || say "WARNING: expired sets could not be removed."
  write_storage_status

  if has_remote; then send_and_report "$id"; else write_status remote '{"configured": false}'; fi
}

send_and_report() { # the newest set
  if step copy_off_server; then
    remote_status succeeded "" "$1"
    say "The remote copy was read back."
  else
    remote_status failed remote "$1"
    say "REMOTE COPY FAILED. The set on this server is good; the next run sends it again, and so does: backup.sh send"
    exit 3
  fi
}

take_lock() {
  mkdir -p "$BACKUP_DIR"
  exec 9> "$BACKUP_DIR/.lock"
  flock -n 9 || { say "Another backup is running."; exit 75; }
}

send() {
  has_remote || fail configuration "BACKUP_REMOTE_REPOSITORY is not set."
  check_config
  take_lock
  trap 'kill_children $$' EXIT
  trap 'exit 143' INT TERM HUP
  local id
  id=$(list_sets | head -1)
  [ -n "$id" ] || fail configuration "There is no backup set to send."
  send_and_report "$id"
}

list() {
  local id
  printf '%-18s %10s %7s  %-42s %s\n' SET "SIZE MB" FILES SCHEMA APPLICATION
  list_sets | while read -r id; do
    jq -r '[.id, ([.parts[].sizeBytes] | add / 1048576 * 10 | round / 10 | tostring), (.files.count | tostring), .database.schemaVersion, .applicationVersion] | @tsv' \
      "$SETS_DIR/$id/manifest.json" 2>/dev/null || printf '%s\t?\t?\tthe manifest cannot be read\t\n' "$id"
  done | awk -F'\t' '{ printf "%-18s %10s %7s  %-42s %s\n", $1, $2, $3, $4, $5 }'
}

service_unit() {
  cat <<UNIT
# Written by backup.sh install.
[Unit]
Description=HospitalMS backup of the database and the uploaded files
Documentation=file:$HERE/backup.sh
Requires=docker.service
After=docker.service network-online.target
Wants=network-online.target
StartLimitIntervalSec=3h
StartLimitBurst=3

[Service]
Type=oneshot
Environment="BACKUP_CONFIG=$CONFIG_FILE"
ExecStart=/usr/bin/env bash "$HERE/backup.sh" run
Restart=on-failure
RestartSec=10min
# 3: only the remote copy failed, and the next run sends it. 75: another run is active.
RestartPreventExitStatus=2 3 75
TimeoutStartSec=6h
UMask=0077
Nice=10
IOSchedulingClass=idle
UNIT
}

timer_unit() {
  cat <<UNIT
# Written by backup.sh install.
[Unit]
Description=Schedule of the HospitalMS backup

[Timer]
OnCalendar=$BACKUP_SCHEDULE
# After an outage, make up for the run that was missed.
Persistent=true
RandomizedDelaySec=5min

[Install]
WantedBy=timers.target
UNIT
}

install_timer() {
  need systemctl systemd-analyze
  check_config
  systemd-analyze calendar "$BACKUP_SCHEDULE" >/dev/null 2>&1 || fail configuration "BACKUP_SCHEDULE is not a systemd calendar expression, such as '*-*-* 01:30:00'."
  (umask 022; service_unit > "$UNITS/hospitalms-backup.service"; timer_unit > "$UNITS/hospitalms-backup.timer")
  systemctl daemon-reload
  systemctl enable --now hospitalms-backup.timer
  systemctl list-timers hospitalms-backup.timer --no-pager
}

usage() { sed -n '2,14p' "$HERE/backup.sh" | sed 's/^# \{0,1\}//' >&2; exit 2; }

main() {
  [ $# -eq 1 ] || usage
  case $1 in
    run) need jq; load_config; run ;;
    send) need jq; load_config; send ;;
    list) need jq; load_config; list ;;
    check-config) load_config; check_config; say "The settings look right." ;;
    remote-init) load_config; check_config; has_remote || fail configuration "BACKUP_REMOTE_REPOSITORY is not set."
      run_restic init; say "The remote repository is ready." ;;
    remote-check) load_config; has_remote || fail configuration "BACKUP_REMOTE_REPOSITORY is not set."
      check_remote_config; run_restic check --read-data; say "Everything in the remote repository can be read." ;;
    install) load_config; install_timer ;;
    print-units) load_config; service_unit; timer_unit ;;
    uninstall) systemctl disable --now hospitalms-backup.timer
      rm -f "$UNITS/hospitalms-backup.service" "$UNITS/hospitalms-backup.timer"; systemctl daemon-reload ;;
    *) usage ;;
  esac
}

# A deploy replaces this file, maybe during a run. bash has read all of it by the time it gets here.
if [ "${BASH_SOURCE[0]}" = "$0" ]; then main "$@"; exit; fi
