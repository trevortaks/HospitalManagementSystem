# Deployment

Every push to `main` runs the tests, builds the images on GitHub, and deploys them to the server
(`.github/workflows/deploy.yml`). The first run also sets the server up: it installs Docker,
generates the database password and JWT secret, adds a site to the nginx already on the server, and
gets an HTTPS certificate. The server's other nginx sites are left alone.

## Setup

In GitHub, open **Settings → Secrets and variables → Actions**.

| Kind | Name | Value |
| --- | --- | --- |
| Secret | `SERVER_PASSWORD` | SSH password of the server |
| Secret | `SITE_PASSWORD` | A password you choose. The browser asks for it until the first Admin account exists. No `"` or `\`. |
| Secret, optional | `SERVER_SSH_KEY` | Private key to use instead of the password (recommended) |
| Variable, recommended | `SERVER_KNOWN_HOSTS` | Server identity, printed as a warning by the first run |
| Variable, optional | `SERVER_HOST`, `SERVER_USER` | Default `139.84.232.29`, `root` |
| Variable, optional | `SITE_ADDRESS` | Default `hospital.portalhub.co.zw` |
| Variable, optional | `SITE_USER` | User name for the browser prompt. Default `hospital` |

Add a DNS **A record** for the site address that points to `139.84.232.29`. The deploy stops early
without it.

Then push to `main`, or run **Actions → Deploy → Run workflow**.
Ports 22, 80 and 443 must be open in the hosting provider's firewall.

## First login

Until the first Admin account exists, the browser asks for `SITE_USER` and `SITE_PASSWORD` before
showing the site.

1. Open the site, pass the browser prompt, and create the first Admin account at `/auth/register`.
   It asks for a setup password: enter `SITE_PASSWORD` again.
2. Run **Actions → Deploy → Run workflow** again. That deploy sees the account and removes the prompt.

That page works without signing in only until the first Admin exists. After that, an Admin adds staff
accounts from **Add account** in the menu.

From then on anyone can open the home page, sign in, and create a patient account, which shows nothing until
reception links it to a record (**Portal Requests**, see [SECURITY.md](SECURITY.md)). Everything else needs an account.
Doctors' calendar feeds (`/calendar-feeds/<secret>.ics`) never ask for a password, because Outlook and
Google cannot answer one; the secret in the address protects them.
The database and the API are not reachable from the internet, with or without the prompt.

## On the server

Everything is in `/opt/hospitalms`.

- `.env` holds the generated secrets. Keep a copy somewhere safe: the database cannot be opened without it.
- `backups/` holds a database dump from before each of the last 7 deploys. These are on the same
  disk and do not include uploaded files, so they do not replace the scheduled backups.
- `backup/` holds the scripts for scheduled, encrypted backups with the uploaded files. **They do nothing until
  you set them up**: see [BACKUP_AND_RECOVERY.md](BACKUP_AND_RECOVERY.md).
- Logs: `docker logs hospitalms-api-1` (or `-web-1`, `-postgres-1`).
- The nginx site is `/etc/nginx/conf.d/hospitalms.conf`. It is rewritten on every deploy.
- A release that does not become healthy is rolled back to the previous images. The database is not
  rolled back.
- Users have to sign in again after each deploy, because sessions are kept in memory.

## Changing the database

The API applies pending migrations when it starts, and the deploy makes a database dump before that. If a migration fails, nothing
of it stays, the API does not start and the deploy goes back to the previous release. That release must still work with the new
tables: add tables and columns, and remove old ones only in a later release.

```bash
dotnet tool restore
```

```bash
cd HospitalMS.Data && dotnet ef migrations add WhatChanges -o Persistence/Migrations
```

Read the generated file before you commit it. Never change a migration, or `BaselineSchema`, that has been deployed.

## Stock and automatic charges

This release adds tables and columns at the first start of the API and changes no existing row. The previous
release runs on the new schema. Nothing takes from stock or charges by itself until it is set up:

1. **Medications**, Stock item: link each medication to the stock item it is dispensed from. The item must be
   counted in what is handed out (tablets, not boxes). Count its stock first.
2. **Automatic Charges**: choose the charge items. Care given before that is not charged afterwards.

## Hospital stays

The release that adds stays creates `Admissions`, `AdmissionNotes`, `MedicationSchedules` and `MedicationDoses` when the API
starts. Existing wards, beds and allocations are not changed. After that release:

1. **Inpatients** lists patients who already had a bed. Register the stay of each, with the doctor and the reason; until then they
   cannot be discharged. Their nights count from the day they got the bed.
2. **Automatic Charges, Hospital stay**: choose the price of a night for each ward type. Without one, nights are not charged. Set the
   prices before the first discharge is approved: nights of stays that ended earlier are not charged afterwards.

## Settings for appointments

This release adds tables, columns and indexes at the first start of the API and changes no existing row. The
previous release runs on the new schema, so rolling back needs no database change. Check the time zone before
staff start: appointments keep the same moment, but pages show it in the hospital's zone instead of UTC.

An Admin sets the time zone on the **Settings** page; that takes effect at once and needs no deploy. The same page
holds the hospital's details, logo, currency, date display and appointment rules:

- Without any of them the application looks and behaves as before, except that amounts no longer show a `$` on some
  pages: until a currency is chosen, amounts have no currency at all.
- **Choose the currency carefully.** When there are prices, invoices or orders already, the Admin has to confirm that
  their amounts are in that currency. After the first invoice, payment or purchase order in it, it can no longer be
  changed. Amounts are never converted.
- Invoices and receipts keep the details, logo and currency they were issued with. Those from before the details were
  set up print as they did then. Prescriptions, reports and summaries always show the present details.
- The logo is stored with the uploaded files, so it is in the backups. It must be a PNG or JPEG of at most 512 KB.
- `Scheduling__DefaultSlotMinutes` counts until an Admin saves another slot length.

The settings below are optional. Add them to `/opt/hospitalms/.env`, then run **Actions → Deploy → Run workflow**.

| Setting | Meaning |
| --- | --- |
| `HOSPITAL_TIME_ZONE` | The time zone until an Admin chooses one on the Settings page, as an IANA name such as `Europe/London`. Without it, or with an unknown name (reported in the API log), it is UTC. The database always keeps UTC. |
| `OVERLAP_CONSTRAINT` | `true` lets PostgreSQL itself refuse overlapping appointments. See below. |

### Switching on the overlap constraint

From this release on, every booking goes through one check that waits its turn per doctor and per patient,
so new overlaps cannot be saved. That needs no action. The constraint is a second line of defence, and is
switched on in stages:

1. **Deploy with the setting off** (the default). Nothing in the database changes.
2. **Read the report.** As an Admin, open **Appointments → Overlap report**. It lists overlapping
   appointments and invalid durations and changes nothing.
3. **Sort out the upcoming ones** by moving or cancelling them. This is never done automatically. Past
   overlaps are history: they stay, and do not stand in the way.
4. **Set `OVERLAP_CONSTRAINT=true`** and deploy. At its next start the API adds the constraint for
   appointments from that day on. This needs the PostgreSQL extension `btree_gist`, which comes with the
   `postgres` image and which the database owner may create.

If something stands in the way (an overlap, a missing extension or permission, a busy table), the API logs
an error and starts without the constraint. The report shows whether it is active.

**Rollback:** set `OVERLAP_CONSTRAINT=false` and remove it on the server. No appointment is affected:

```bash
docker exec -it hospitalms-postgres-1 psql -U hospitalms -d hospitalms -c 'ALTER TABLE "Appointments" DROP CONSTRAINT IF EXISTS "EX_Appointments_Doctor_NoOverlap", DROP CONSTRAINT IF EXISTS "EX_Appointments_Patient_NoOverlap"'
```

The previous release also runs with the constraint in place (it shows a general error when staff pick a taken time),
so rolling back the application does not need this.
