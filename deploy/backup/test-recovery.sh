#!/usr/bin/env bash
# Proves that backups can be restored, with synthetic data in containers that exist only for this test.
#   test-recovery.sh --app-dir <published HospitalMS.API>     or     --app-image <image>
# Needs docker, age, restic, jq. Never uses a running installation. About a minute.
set -euo pipefail
umask 077
HERE=$(dirname "$(readlink -f "$0")")
RUN=hmsbackuptest-$$-$(od -An -N3 -tx1 /dev/urandom | tr -d ' \n')
WORK=$(mktemp -d)
LABEL="hospitalms.backup-test=$RUN"
S3_IMAGE=versity/versitygw:v1.12.0
PASSED=0

cleanup() { # only what this run made
  local code=$? ids
  set +e
  trap - EXIT
  kill $(jobs -p) 2>/dev/null
  ids=$(docker ps -aq --filter "label=$LABEL"); [ -z "$ids" ] || docker rm -f -v $ids >/dev/null
  ids=$(docker volume ls -q --filter "label=$LABEL"); [ -z "$ids" ] || docker volume rm $ids >/dev/null
  ids=$(docker network ls -q --filter "label=$LABEL"); [ -z "$ids" ] || docker network rm $ids >/dev/null
  [ -z "${KEPT:-}" ] || bash "$HERE/restore.sh" remove "$KEPT"
  [ -z "${APP_DIR:-}" ] || docker rmi -f "$RUN-app" >/dev/null 2>&1
  [ "$code" = 0 ] || { echo "--- output of the last step" >&2; tail -30 "$WORK/output" >&2; }
  rm -rf -- "$WORK"
  exit "$code"
}
trap cleanup EXIT
trap 'exit 143' INT TERM HUP

die() { echo "FAILED: $*" >&2; exit 1; }
ok() { PASSED=$((PASSED + 1)); echo "ok $PASSED - $*"; }

backup() { BACKUP_CONFIG="${CONFIG:-$WORK/backup.env}" BACKUP_RETRY_SECONDS=0 bash "$HERE/backup.sh" "$@" > "$WORK/output" 2>&1; }
restore() { BACKUP_CONFIG="${CONFIG:-$WORK/backup.env}" BACKUP_RETRY_SECONDS=0 bash "$HERE/restore.sh" "$@" > "$WORK/output" 2>&1; }
expect() { # exit-code text command...: the command must end like that and say this
  local want=$1 text=$2 code=0
  shift 2
  "$@" || code=$?
  [ "$code" = "$want" ] || die "exit code $code instead of $want: $*"
  grep -qF -- "$text" "$WORK/output" || die "'$text' was not said: $*"
}
status() { jq -r "$2" "$WORK/status/$1.json"; }
sets() { find "$WORK/backups/sets" -mindepth 1 -maxdepth 1 -printf '%f\n' | sort; }
sql() { docker exec -i "$RUN-postgres" psql -qAtX -v ON_ERROR_STOP=1 -U hospitalms -d hospitalms "$@"; }
no_leftovers() { [ -z "$(docker ps -aq --filter label=hospitalms.recovery="$1"; docker volume ls -q --filter label=hospitalms.recovery="$1"; docker network ls -q --filter label=hospitalms.recovery="$1")" ]; }

APP_DIR="" APP_IMAGE=""
while [ $# -gt 1 ]; do
  case $1 in --app-dir) APP_DIR=$(realpath "$2") ;; --app-image) APP_IMAGE=$2 ;; *) die "unknown option $1" ;; esac
  shift 2
done
[ -n "$APP_DIR$APP_IMAGE" ] || { sed -n '2,5p' "$0" >&2; exit 2; }
for tool in docker age age-keygen restic jq; do command -v "$tool" >/dev/null || die "$tool is not installed"; done

# ── 1. A HospitalMS of its own ─────────────────────────────────────────────────

if [ -n "$APP_DIR" ]; then
  APP_IMAGE=$RUN-app
  printf 'FROM mcr.microsoft.com/dotnet/aspnet:10.0\nWORKDIR /app\nCOPY . ./\n' | docker build -q -t "$APP_IMAGE" -f - "$APP_DIR" >/dev/null
fi
docker network create --label "$LABEL" "$RUN" >/dev/null
docker volume create --label "$LABEL" "$RUN-uploads" >/dev/null
docker run -d --name "$RUN-postgres" --label "$LABEL" --network "$RUN" -e POSTGRES_USER=hospitalms -e POSTGRES_DB=hospitalms \
  -e POSTGRES_PASSWORD=synthetic postgres:16-alpine >/dev/null
docker run -d --name "$RUN-s3" --label "$LABEL" -p 127.0.0.1::7070 --tmpfs /data -e ROOT_ACCESS_KEY=synthetic -e ROOT_SECRET_KEY=synthetic-secret \
  "$S3_IMAGE" --port :7070 posix /data >/dev/null
for _ in $(seq 60); do docker exec "$RUN-postgres" pg_isready -q -h 127.0.0.1 -U hospitalms && break; sleep 0.5; done
CONNECTION="Host=$RUN-postgres;Database=hospitalms;Username=hospitalms;Password=synthetic"
# The API as it starts in production; it makes the tables.
docker run -d --name "$RUN-api" --label "$LABEL" --network "$RUN" -e "ConnectionStrings__hospitalms=$CONNECTION" \
  -e JwtSettings__Secret=synthetic-secret-of-at-least-32-characters --entrypoint dotnet "$APP_IMAGE" HospitalMS.API.dll >/dev/null
for _ in $(seq 60); do docker logs "$RUN-api" 2>&1 | grep -q 'Database schema ready' && break; sleep 0.5; done
docker rm -f "$RUN-api" >/dev/null
[ "$(sql -c 'SELECT count(*) > 1 FROM "__EFMigrationsHistory"')" = t ] || die "the API did not apply its migrations"
sql < "$HERE/tests/synthetic-data.sql"
docker run --rm -v "$RUN-uploads:/data" --entrypoint sh postgres:16-alpine -c '
  cd /data && for i in 1 2 3 4 5; do head -c $((i * 70000)) /dev/urandom > "$i.pdf"; done
  mkdir scans && echo "synthetic" > "scans/a name with spaces and ü.txt" && : > empty.bin'
ok "current migrations, synthetic records and synthetic files in a new environment"

# ── 2. Settings that must be refused ───────────────────────────────────────────

mkdir "$WORK/keys" "$WORK/status" "$WORK/bin"
age-keygen -o "$WORK/keys/identity.txt" 2>/dev/null
age-keygen -o "$WORK/keys/other.txt" 2>/dev/null
echo synthetic-restic-password > "$WORK/keys/restic-password"
printf 'AWS_ACCESS_KEY_ID=synthetic\nAWS_SECRET_ACCESS_KEY=synthetic-secret\n' > "$WORK/keys/s3"
printf '#!/bin/sh\necho "$1" >> "%s/alerts"\n' "$WORK" > "$WORK/bin/alert"; chmod +x "$WORK/bin/alert"
S3_PORT=$(docker port "$RUN-s3" 7070 | sed 's/.*://')
cat > "$WORK/backup.env" <<SETTINGS
BACKUP_DIR=$WORK/backups
BACKUP_STATUS_DIR=$WORK/status
BACKUP_AGE_RECIPIENTS=$(age-keygen -y "$WORK/keys/identity.txt")
BACKUP_POSTGRES_CONTAINER=$RUN-postgres
BACKUP_FILES_VOLUME=$RUN-uploads
BACKUP_RELEASE_FILE=$WORK/release
BACKUP_MIN_FREE_MB=10
BACKUP_ON_FAILURE=$WORK/bin/alert
SETTINGS
echo test-release > "$WORK/release"
variant() { rm -f "$WORK/variant.env"; grep -v "^${1%%=*}=" "$WORK/backup.env" > "$WORK/variant.env" || true; echo "$1" >> "$WORK/variant.env"; } # one setting replaced

variant "BACKUP_AGE_RECIPIENTS="
CONFIG=$WORK/variant.env expect 1 "Backups are always encrypted" backup run
variant "BACKUP_AGE_RECIPIENTS=$(grep AGE-SECRET-KEY "$WORK/keys/identity.txt")"
CONFIG=$WORK/variant.env expect 1 "Only the public key" backup run
[ "$(status last-attempt .failure)" = configuration ] || die "the status does not say why"
variant "BACKUP_DIRR=/tmp"
CONFIG=$WORK/variant.env expect 1 "Unknown setting" backup run
chmod 644 "$WORK/variant.env"
CONFIG=$WORK/variant.env expect 1 "can be read by others" backup run
variant "BACKUP_REMOTE_REPOSITORY=s3:http://storage.example/bucket"
CONFIG=$WORK/variant.env expect 1 "must use https" backup check-config
ok "no key, a secret key on the server, unknown settings, readable settings and plain http are refused"

# ── 3. A backup, and a complete restore of it ──────────────────────────────────

backup run || die "the backup failed"
FIRST=$(sets)
[ "$(status last-success .set)" = "$FIRST" ] && [ "$(status last-attempt .outcome)" = succeeded ] || die "the status is wrong"
[ "$(status last-success .fileCount)" = 7 ] || die "not all files were counted"
[ "$(status remote .configured)" = false ] || die "remote backups must be off until configured"
[ "$(status last-success .applicationVersion)" = test-release ] || die "the release is not recorded"
! grep -rqE 'Synthetic|O.Example' "$WORK/backups" "$WORK/status" "$WORK/output" || die "patient data can be read outside the encrypted parts"
ok "a backup set of database and files, verified, without readable patient data"

expect 0 "complete, with the right checksums" restore verify "$FIRST"
expect 0 "everything inside can be read" restore verify "$FIRST" --identity "$WORK/keys/identity.txt"

KEPT=hospitalms-recovery-$RUN
restore test "$FIRST" --identity "$WORK/keys/identity.txt" --app-image "$APP_IMAGE" --name "$KEPT" --keep || die "the restore failed"
cp "$WORK/output" "$WORK/report"
[ "$(status last-recovery-check '.outcome + " " + .set')" = "succeeded $FIRST" ] || die "the recovery check is not in the status"
grep -q 'application: current: [1-9]' "$WORK/report" || die "the application did not read the restored database"
grep -E '^  [a-z]+: ' "$WORK/report"
# The same questions to the original and to the copy, not through the script that is tested.
# PostgreSQL writes the casts in a condition differently after a restore; without them it is the same text.
cat > "$WORK/questions.sql" <<'SQL'
SELECT count(*), md5(string_agg(p::text, '|' ORDER BY p."Id")) FROM "Patients" p;
SELECT count(*), sum(y."Amount") FROM "Payments" y JOIN "Invoices" i ON i."Id" = y."InvoiceId" JOIN "InvoiceLineItems" l ON l."InvoiceId" = i."Id"
  JOIN "ClinicalEncounters" e ON e."Id" = i."EncounterId" JOIN "Patients" p ON p."Id" = e."PatientId" AND p."Id" = i."PatientId";
SELECT count(*), md5(string_agg(r::text, '|' ORDER BY r."Id")) FROM "Prescriptions" r JOIN "ClinicalEncounters" e ON e."Id" = r."EncounterId";
SELECT count(*), md5(string_agg(regexp_replace(indexdef, '::character varying|::text(\[\])?|[()]', '', 'g'), '|' ORDER BY indexname)) FROM pg_indexes WHERE schemaname = 'public';
SELECT count(*), md5(string_agg(regexp_replace(pg_get_constraintdef(oid), '::character varying|::text(\[\])?|[()]', '', 'g'), '|' ORDER BY conrelid::regclass::text, conname)) FROM pg_constraint WHERE connamespace = 'public'::regnamespace;
SQL
sql < "$WORK/questions.sql" > "$WORK/original"
docker exec -i "$KEPT" psql -qAtX -v ON_ERROR_STOP=1 -U hospitalms -d hospitalms < "$WORK/questions.sql" > "$WORK/copy"
[ -s "$WORK/original" ] && cmp "$WORK/original" "$WORK/copy" || die "the restored records differ"
grep -q '^500|6170.00$' "$WORK/copy" || die "the relationships are not what was put in"
checksums() { docker run --rm -v "$1:/data:ro" --entrypoint sh postgres:16-alpine -c 'cd /data && find . -type f -exec sha256sum {} + | sort'; }
[ "$(checksums "$RUN-uploads")" = "$(checksums "$KEPT-files")" ] || die "the restored files differ"
ok "restored into an empty environment: records, relationships, indexes, files and the application's own check"

expect 1 "never writes into something that exists" restore test "$FIRST" --identity "$WORK/keys/identity.txt" --app-image none --name "$KEPT"
expect 1 "must start with 'hospitalms-recovery-'" restore test "$FIRST" --identity "$WORK/keys/identity.txt" --name hospitalms
expect 1 "must start with 'hospitalms-recovery-'" restore test "$FIRST" --identity "$WORK/keys/identity.txt" --name "$RUN-postgres"
expect 1 "Only environments named" restore remove "$RUN-postgres"
expect 1 "already exists" restore extract "$FIRST" --identity "$WORK/keys/identity.txt" --to "$WORK/status"
[ "$(status last-recovery-check .outcome)" = succeeded ] || die "a refused command must not count as a failed recovery"
sql < "$WORK/questions.sql" | cmp - "$WORK/original" || die "the original database changed"
restore remove "$KEPT" && no_leftovers "$KEPT" || die "the environment was not removed"
KEPT=""
ok "existing databases, volumes and directories are refused as a target"

# ── 4. Sets and keys that must not be accepted ─────────────────────────────────

damaged() { rm -rf "$WORK/damaged"; mkdir "$WORK/damaged"; cp -r "$WORK/backups/sets/$FIRST" "$WORK/damaged/"; }
IDENTITY=(--identity "$WORK/keys/identity.txt" --app-image none)
damaged; printf 'X' | dd of="$WORK/damaged/$FIRST/database.dump.age" bs=1 seek=5000 conv=notrunc status=none
expect 1 "its checksum is wrong" restore test "$WORK/damaged/$FIRST" "${IDENTITY[@]}"
[ "$(status last-recovery-check '.outcome + " " + .failure')" = "failed damaged-set" ] || die "the failed recovery is not in the status"
# Someone who also corrects the checksums still cannot change the content: age notices.
size=$(stat -c %s "$WORK/damaged/$FIRST/database.dump.age"); sum=$(sha256sum < "$WORK/damaged/$FIRST/database.dump.age" | cut -d' ' -f1)
jq --arg h "$sum" --argjson s "$size" '(.parts[] | select(.name == "database.dump.age")) |= (.sha256 = $h | .sizeBytes = $s)' "$WORK/damaged/$FIRST/manifest.json" > "$WORK/m" && mv "$WORK/m" "$WORK/damaged/$FIRST/manifest.json"
sha256sum < "$WORK/damaged/$FIRST/manifest.json" | cut -d' ' -f1 > "$WORK/damaged/$FIRST/manifest.sha256"
FORGED=hospitalms-recovery-forged-$$
expect 1 "The database could not be restored" restore test "$WORK/damaged/$FIRST" "${IDENTITY[@]}" --name "$FORGED"
no_leftovers "$FORGED" || die "a failed restore left something behind"
damaged; truncate -s -100 "$WORK/damaged/$FIRST/files.tar.gz.age"
expect 1 "does not have the recorded size" restore verify "$WORK/damaged/$FIRST"
damaged; rm "$WORK/damaged/$FIRST/files.tar.gz.age"
expect 1 "files.tar.gz.age is missing" restore verify "$WORK/damaged/$FIRST"
damaged; rm "$WORK/damaged/$FIRST/manifest.json"
expect 1 "the manifest is missing" restore verify "$WORK/damaged/$FIRST"
damaged; sed -i 's/test-release/other-release/' "$WORK/damaged/$FIRST/manifest.json"
expect 1 "the manifest is damaged" restore verify "$WORK/damaged/$FIRST"
ok "damaged, forged and incomplete sets are refused, and a failed restore cleans up"

expect 1 "needs the secret key" restore test "$FIRST"
expect 1 "does not exist or cannot be read" restore test "$FIRST" --identity "$WORK/keys/none.txt"
expect 1 "encrypted for another key" restore test "$FIRST" --identity "$WORK/keys/other.txt"
cp "$WORK/keys/identity.txt" "$WORK/backups/identity.txt"
expect 1 "stored with the backups" restore test "$FIRST" --identity "$WORK/backups/identity.txt"
rm "$WORK/backups/identity.txt"
ok "missing keys, wrong keys and keys beside the backups are refused"

# ── 5. Backups that go wrong keep the good ones ────────────────────────────────

unchanged() { [ "$(sets)" = "$FIRST" ] || die "the good set is gone, or a bad one was added: $1"; [ -z "$(find "$WORK/backups" -maxdepth 1 -name '.incomplete-*')" ] || die "an incomplete set was left: $1"; }
wait_for() { local _; for _ in $(seq 100); do ! "$@" >/dev/null 2>&1 || return 0; sleep 0.1; done; die "waited too long for: $*"; }
dumping() { [ -n "$(find "$WORK/backups" -maxdepth 1 -name '.incomplete-*')" ]; }

variant "BACKUP_MIN_FREE_MB=999999"; sed -i '/^BACKUP_KEEP/d' "$WORK/variant.env"
CONFIG=$WORK/variant.env expect 1 "No backup was removed" backup run
[ "$(status last-attempt .failure)" = disk-space ] || die "the status does not name the disk"; unchanged "disk full before"
# A limit on the size of a file stops the writing halfway, as a full disk does.
code=0; (ulimit -f 100; backup run) || code=$?
[ "$code" != 0 ] || die "a backup that could not be written counts as good"; unchanged "disk full halfway"
variant "BACKUP_FILES_VOLUME=$RUN-no-such-volume"
CONFIG=$WORK/variant.env expect 1 "does not exist" backup run; unchanged "no volume"
! docker volume inspect "$RUN-no-such-volume" >/dev/null 2>&1 || die "the backup created an empty volume"

# A lock keeps the backup busy while it is interrupted.
sql -c 'BEGIN; LOCK TABLE "Patients" IN ACCESS EXCLUSIVE MODE; SELECT pg_sleep(300)' >/dev/null 2>&1 &
wait_for sh -c "docker exec $RUN-postgres psql -U hospitalms -d hospitalms -qAtc \"SELECT count(*) FROM pg_locks WHERE mode = 'AccessExclusiveLock' AND granted AND relation = '\\\"Patients\\\"'::regclass\" | grep -q 1"
BACKUP_CONFIG=$WORK/backup.env bash "$HERE/backup.sh" run > "$WORK/interrupted" 2>&1 & BUSY=$!
wait_for dumping
expect 75 "Another backup is running" backup run
[ "$(status last-attempt .outcome)" = running ] || die "the second run changed the status of the first"
kill -TERM "$BUSY"; code=0; wait "$BUSY" || code=$?
[ "$code" = 143 ] && [ "$(status last-attempt .failure)" = interrupted ] || die "the interruption was not reported"; unchanged interrupted
BACKUP_CONFIG=$WORK/backup.env bash "$HERE/backup.sh" run > "$WORK/interrupted" 2>&1 & BUSY=$!
wait_for dumping
kill -KILL "$BUSY"; wait "$BUSY" 2>/dev/null || true
dumping || die "expected something left of a killed run"
sql -c "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE pid <> pg_backend_pid() AND datname = 'hospitalms'" >/dev/null
wait_for flock -n "$WORK/backups/.lock" true
docker stop -t 2 "$RUN-postgres" >/dev/null
expect 1 "BACKUP FAILED (database)" backup run; unchanged "database down"
docker start "$RUN-postgres" >/dev/null
wait_for docker exec "$RUN-postgres" pg_isready -q -h 127.0.0.1 -U hospitalms
grep -q '^interrupted$' "$WORK/alerts" && grep -q '^database$' "$WORK/alerts" || die "BACKUP_ON_FAILURE was not called"
ok "full disks, missing volumes, interruptions, crashes and a stopped database leave the good set alone"

# ── 6. Off the server, to S3-compatible storage ────────────────────────────────

cat >> "$WORK/backup.env" <<SETTINGS
BACKUP_REMOTE_REPOSITORY=s3:http://127.0.0.1:$S3_PORT/backups
BACKUP_REMOTE_PASSWORD_FILE=$WORK/keys/restic-password
BACKUP_REMOTE_CREDENTIALS_FILE=$WORK/keys/s3
BACKUP_REMOTE_ATTEMPTS=2
SETTINGS
backup remote-init || die "the remote repository could not be created"
# Storage that does not answer: a port where nothing listens.
sed "s/:$S3_PORT\//:9\//" "$WORK/backup.env" > "$WORK/variant.env"
echo BACKUP_REMOTE_ANSWER_SECONDS=5 >> "$WORK/variant.env"
code=0; CONFIG=$WORK/variant.env backup run || code=$?
[ "$code" = 3 ] || die "exit code $code instead of 3 while the storage is down"
[ "$(status last-attempt .outcome)" = succeeded ] && [ "$(status remote '.outcome + " " + .failure')" = "failed remote" ] || die "the status must tell local and remote apart"
UNSENT=$(sets)
[ -n "$UNSENT" ] && [ "$UNSENT" != "$FIRST" ] || die "the local set must stay when the remote copy fails"
backup send || die "the set could not be sent later"
restore list --remote; grep -qx "$UNSENT" "$WORK/output" || die "the unsent set is not in the remote repository"
sleep 1; backup run || die "the backup with a remote copy failed"
[ "$(status remote .outcome)" = succeeded ] || die "the remote copy is not in the status"
backup remote-check || die "the remote repository is damaged"
LAST=$(sets | tail -1)
restore fetch "$LAST" --to "$WORK/fetched" || die "the set could not be fetched"
diff -r "$WORK/backups/sets/$LAST" "$WORK/fetched/$LAST" || die "the fetched set differs"
expect 0 "everything inside can be read" restore verify "$WORK/fetched/$LAST" --identity "$WORK/keys/identity.txt"
expect 1 "has no set" restore fetch 20000101T000000Z --to "$WORK/fetched"
! grep -rqE 'synthetic-secret|synthetic-restic|AGE-SECRET' "$WORK/output" "$WORK/status" "$WORK/interrupted" || die "a secret was printed"
ok "encrypted copies on S3 storage: sent, read back, fetched, and sent later after an outage"

# ── 7. Expiry ──────────────────────────────────────────────────────────────────

. "$HERE/backup.sh"
# One set a day at 01:30 for 800 days, up to Thursday 31 December 2026.
kept() { diff <(cat "$WORK/days") <(expired_sets "$@" < "$WORK/days") | sed -n 's/^< //p' | cut -c1-8 | paste -sd' '; }
for i in $(seq 0 799); do date -u -d "2026-12-31 -$i days" +%Y%m%dT013000Z; done > "$WORK/days"
[ "$(kept 3 0 0)" = "20261231 20261230 20261229" ] || die "daily expiry: $(kept 3 0 0)"
[ "$(kept 0 3 0)" = "20261231 20261227 20261220" ] || die "weekly expiry: $(kept 0 3 0)"
[ "$(kept 0 0 3)" = "20261231 20261130 20261031" ] || die "monthly expiry: $(kept 0 0 3)"
[ "$(kept 2 2 2)" = "20261231 20261230 20261227 20261130" ] || die "all together: $(kept 2 2 2)"
printf '20200101T000000Z\n20190101T000000Z\n' | expired_sets 1 1 1 | cmp -s - <(echo 20190101T000000Z) || die "the newest set must stay, however old"
variant "BACKUP_KEEP_DAILY=1"; printf 'BACKUP_KEEP_WEEKLY=0\nBACKUP_KEEP_MONTHLY=0\n' >> "$WORK/variant.env"
mkdir "$WORK/backups/sets/not-a-set"
sed -i '/^BACKUP_REMOTE/d' "$WORK/variant.env"
CONFIG=$WORK/variant.env backup run || die "the backup failed"
[ "$(sets | grep -c '^20')" = 1 ] && [ -d "$WORK/backups/sets/not-a-set" ] || die "expiry removed too much or too little"
ok "expiry by day, week and month, only after a good backup, and only of backup sets"

if command -v systemd-analyze >/dev/null; then
  CONFIG="" ; BACKUP_CONFIG=$WORK/backup.env bash "$HERE/backup.sh" print-units > "$WORK/units"
  sed -n '/Schedule/q;p' "$WORK/units" | grep -q 'ExecStart=.*backup.sh" run' || die "the service does not start the backup"
  systemd-analyze calendar "$(sed -n 's/^OnCalendar=//p' "$WORK/units")" >/dev/null || die "the schedule is not valid"
  ok "systemd accepts the schedule"
fi
echo "All $PASSED groups of checks passed in $SECONDS seconds."
