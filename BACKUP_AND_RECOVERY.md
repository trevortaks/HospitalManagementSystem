# Backup and recovery

Scheduled, encrypted backups of the database and the uploaded files, apart from any deploy. Nothing runs until
someone sets it up on the server: a deploy only brings the scripts to `/opt/hospitalms/backup/`.

| | Before each deploy (`deploy.sh`) | Scheduled (`backup/backup.sh`) |
| --- | --- | --- |
| Contents | Database | Database and uploaded files, as one set |
| When | At each deploy | On a schedule, daily by default |
| Encrypted | No | Always |
| Kept | The last 7, in `/opt/hospitalms/backups/` | By day, week and month, in `/var/backups/hospitalms/` |
| Off the server | No | Optional |
| Meant for | Undoing a bad release | Loss of data, of the disk, or of the server |

Both keep working beside each other.

## Setup

On the server, as root. It needs `age`, which Debian 12, Ubuntu 22.04 and later have. It was tested on Ubuntu 24.04.

**1. Make a key, on another computer.** Not on the server: whoever has the secret key can read every backup.

```bash
age-keygen -o hospitalms-backup-key.txt
```

It prints the public key, `age1...`. Keep the file in two safe places, such as a password manager and a safe.
**Without it no backup can ever be opened**, by anyone.

**2. Install the programs.** `restic` is only needed for copies off the server.

```bash
apt-get update && apt-get install -y age jq restic
```

**3. Write the settings**, and put the public key in `BACKUP_AGE_RECIPIENTS`:

```bash
install -m 600 /opt/hospitalms/backup/backup.env.example /opt/hospitalms/backup.env
```

```bash
nano /opt/hospitalms/backup.env
```

**4. Make the first backup by hand**, then switch on the schedule:

```bash
bash /opt/hospitalms/backup/backup.sh run
```

```bash
bash /opt/hospitalms/backup/backup.sh install
```

**5. Test that it can be restored** ([below](#testing-a-restore)). Until then you do not know that you have a backup.

Also keep a copy of `/opt/hospitalms/.env` (with `MFA_KEY`, if you set one) and `backup.env` somewhere safe. They are not in the backups. A new server
can do without them, but then everyone has to sign in again and you have to write the settings again.

### Copies off the server

Off until `BACKUP_REMOTE_REPOSITORY` is set. The copies are made with [restic](https://restic.net), which works with any
S3-compatible storage, SFTP and others. No provider is built in, and none is needed. The sets are encrypted before restic
encrypts them again, so neither the provider nor someone with the restic password can read them.

1. Create a bucket and an access key for it alone. Switch on versioning or object lock if the provider has it: whoever
   takes over the server also has this access key and could delete the copies.
2. Write a long random password to `/opt/hospitalms/restic-password` and the access key to `/opt/hospitalms/restic-credentials`,
   as `AWS_ACCESS_KEY_ID=...` and `AWS_SECRET_ACCESS_KEY=...`. Then `chmod 600` both. Keep a copy of the password with the key of step 1 above.
3. Set `BACKUP_REMOTE_REPOSITORY`, `BACKUP_REMOTE_PASSWORD_FILE` and `BACKUP_REMOTE_CREDENTIALS_FILE` in `backup.env`.
4. Create the repository, once, and send the newest set:

```bash
bash /opt/hospitalms/backup/backup.sh remote-init
```

```bash
bash /opt/hospitalms/backup/backup.sh send
```

Each copy is downloaded again and compared (`BACKUP_REMOTE_VERIFY=full`). If the provider charges for downloads and the files
are large, choose `manifest` and run `backup.sh remote-check` from time to time. When the storage cannot be reached, the run
tries again, reports the failure, and keeps the local set; the next run sends what is missing.

Only `https`, SFTP and local paths are accepted. Look at the laws and contracts that apply to health data before you choose where it goes.

## What a backup is

`/var/backups/hospitalms/sets/20261228T013000Z/`, named after its start in UTC:

| File | Contents |
| --- | --- |
| `database.dump.age` | `pg_dump` in custom format, compressed |
| `files.tar.gz.age` | The volume with the uploaded files |
| `inventory.txt.age` | Rows of each table and checksum of each file, for the check after a restore |
| `manifest.json`, `manifest.sha256` | Time, application version, database version, sizes and checksums. Readable, without patient data |

- The rows are counted in the same snapshot that is dumped. The files are read after the database, so every file that a
  record names is there. Files uploaded during a backup may be in it without their record, which does no harm.
- While it is written, the dump is also read by `pg_restore` and the archive by `tar`. Afterwards what is on the disk is compared with what was sent.
- A set gets its name in one step when it is complete. Until then it is `.incomplete-...`, which nothing takes for a backup.
- Expired sets are removed only after a new one is complete and verified. The newest is always kept. Of several sets on one day only the newest stays.
- Only one run at a time; a second one stops with exit code 75.

## Monitoring

**System Status** in the menu, for Admins, shows the age of the last good backup, failures, the last recovery test, the copies
off the server and free space. Problems also appear on the bell. The page only reads the status files in `/var/lib/hospitalms-backup/status`;
the application cannot start, open or restore a backup, and has no access to Docker or the keys.

The page is of no use when the server is down or nobody looks. Set `BACKUP_ON_FAILURE` to a program that tells someone.

```bash
systemctl list-timers hospitalms-backup.timer
```

```bash
journalctl -u hospitalms-backup.service --since "2 days ago"
```

| Exit code | Meaning |
| --- | --- |
| 0 | Done |
| 1 | Failed; the older sets are untouched. systemd tries again up to twice, after 10 minutes each |
| 3 | The local set is good, its remote copy failed |
| 75 | Another run is active |

## Testing a restore

Do this after the setup, after each change to it, and every three months. It restores into a **new** database and a **new**
volume in their own network, compares every table and file with the inventory, lets the application read the result, and
removes everything again. The live system is only read.

The secret key is needed for this. Put it in memory, not on the disk, and remove it afterwards:

```bash
install -m 600 /dev/null /dev/shm/key && nano /dev/shm/key
```

```bash
bash /opt/hospitalms/backup/restore.sh list
```

```bash
bash /opt/hospitalms/backup/restore.sh test 20261228T013000Z --identity /dev/shm/key
```

```bash
rm /dev/shm/key
```

It prints a report with the time it took. With `--keep` the environment stays, so that you can look at it with
`docker exec -it hospitalms-recovery-... psql -U hospitalms`; remove it with `restore.sh remove <name>`, because it holds patient data.

The same works on any computer with Docker, age and jq: copy `deploy/backup/` and a set there and give the path of the set
instead of its name. That keeps the key off the server, but System Status then does not know about the test.

Without the key, `restore.sh verify <set>` checks sizes and checksums. With `--identity` it also reads everything inside.

## Recovery of the live system

By hand, on purpose. No script and no page restores over the live database, and the steps below keep what is there now.
**Decide first who may order this**, and write down who did.

Everything entered after the backup is not in it. Look first whether a smaller correction is enough: restore with `--keep`
and copy over only what is missing.

**0. Have a server that runs.** For a new server, change the DNS record and run **Actions → Deploy**, which installs an empty HospitalMS.
Then set up the backups as above, and get the set: from the old disk, or with `restore.sh fetch <set> --to /var/backups/hospitalms/sets`.

**1. Test the set** as above. Go on only if it succeeds. If there is any doubt about the current database, make another backup of it now.

**2. Decrypt it**:

```bash
bash /opt/hospitalms/backup/restore.sh extract 20261228T013000Z --identity /dev/shm/key --to /root/recovery
```

**3. Stop the application**, not the database:

```bash
docker stop hospitalms-web-1 hospitalms-api-1
```

**4. Restore into a new database** beside the current one:

```bash
docker exec hospitalms-postgres-1 createdb -U hospitalms hospitalms_restored
```

```bash
docker exec -i hospitalms-postgres-1 pg_restore --no-owner --exit-on-error --single-transaction -U hospitalms -d hospitalms_restored < /root/recovery/database.dump
```

**5. Swap the names.** If step 4 reported an error, do not: start the application again and nothing has changed.

```bash
docker exec hospitalms-postgres-1 psql -U hospitalms -d postgres -c 'ALTER DATABASE hospitalms RENAME TO hospitalms_before_recovery' -c 'ALTER DATABASE hospitalms_restored RENAME TO hospitalms'
```

**6. Add the uploaded files that are missing.** Existing files stay as they are; uploaded files never change after they were saved.

```bash
tar --skip-old-files -xzf /root/recovery/files.tar.gz -C "$(docker volume inspect -f '{{.Mountpoint}}' hospitalms_uploads)"
```

**7. Start and look.** The API applies the migrations that the backup does not have yet.

```bash
docker start hospitalms-api-1 hospitalms-web-1
```

Sign in, open a patient, an invoice and System Status. Compare the newest records with what people remember.
Accounts are as they were too: someone deactivated after the backup is active again, and old passwords count again.

**To undo**, stop the application, swap the two names back in the same way, and start it.

**8. Clean up**, only when everyone agrees that the result is right. The first command deletes the decrypted data, the second the former database.

```bash
rm -r /root/recovery /dev/shm/key
```

```bash
docker exec hospitalms-postgres-1 dropdb -U hospitalms hospitalms_before_recovery
```

## Recovery objectives (proposal)

These are recommendations. **The hospital has to decide and approve them**, together with a way to work on paper meanwhile.

| | Proposal | What it follows from |
| --- | --- | --- |
| Data that may be lost (RPO) | 24 hours | One backup a day. For less, run it more often, such as `BACKUP_SCHEDULE=*-*-* 00/6:30:00` for 6 hours; the older sets of a day expire with the next one |
| Time until it works again (RTO), server is there | 2 hours | Mostly for deciding and checking. Your recovery test shows how long the restore itself takes |
| Time until it works again, new server | 8 hours | Ordering a server, DNS, deploy, download of the copy |
| Recovery test | Every 3 months | System Status reminds after 90 days |

For less than an hour of loss, PostgreSQL's continuous archiving would be needed, which this does not do.

## Troubleshooting

| Message | What to do |
| --- | --- |
| `BACKUP_AGE_RECIPIENTS is empty` or `holds a secret key` | Put the **public** key there. If the secret key was on the server, make a new pair |
| `can be read by others` | `chmod 600` the file |
| `Not enough space` | Free space, move `BACKUP_DIR`, or keep fewer sets. Nothing is deleted to make room |
| `The container ... does not exist`, `The database did not answer` | `docker ps`; `docker logs hospitalms-postgres-1` |
| `The database could not be dumped completely` | Often a table that was locked for over a minute, for example by a migration during a deploy. Run it again |
| `The new set is damaged` | Check the disk (`dmesg`, `smartctl`). The bad set is in `.damaged-...`; delete it when you no longer need it |
| `encrypted for another key` | The key was replaced. `manifest.json` names the public key; look for its secret half |
| `its checksum is wrong`, `is missing` | Use another set, or `restore.sh fetch` the copy |
| `The remote storage did not answer` | Address, access key, clock of the server. Then `backup.sh send` |
| `already exists` for a restore | A restore only goes to new places. Choose another `--name` or `--to` |

**Replacing the key:** put the new public key in `backup.env`. Older sets still need the old secret key, so keep it until the last of them has expired.

**Switching it off:** `backup.sh uninstall`. The sets stay.

## For developers

`deploy/backup/test-recovery.sh` makes an installation of its own with synthetic data, backs it up, restores it, and compares both. It also
damages sets, takes keys away, fills disks, kills runs and switches off the storage, for which it starts an S3-compatible server on this
computer. CI runs it on every pull request and before every deploy. It never touches a running HospitalMS and removes only what it made.

```bash
dotnet publish HospitalMS.API -c Release -o /tmp/hospitalms-api /p:UseAppHost=false
```

```bash
bash deploy/backup/test-recovery.sh --app-dir /tmp/hospitalms-api
```

`dotnet HospitalMS.API.dll --check-database` answers whether a release can use a database. It changes nothing unless `--migrate` is added.
