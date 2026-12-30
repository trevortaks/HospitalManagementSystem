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
- Users have to sign in again after each deploy, because sessions are kept in memory. `SESSION_STORE` changes that, see below.

## Accounts and email

The release that adds account management creates `AccountTokens`, `UserAuthenticators` and `WebSessions` and two empty columns in
`Users` when the API starts. Existing accounts, passwords and open sessions stay valid. **None of the settings below is needed**:
without them an Admin replaces forgotten passwords with a link to hand over (**Users**, the account, *Create a link to hand over*).

Add settings to `/opt/hospitalms/.env`, then run **Actions → Deploy → Run workflow**. A wrong value stops the API at the start,
with the name of the setting in its log, and the deploy goes back to the previous release.

| Setting | Meaning |
| --- | --- |
| `EMAIL_PROVIDER` | `Smtp` switches email on. Empty: nothing is sent. |
| `EMAIL_FROM`, `EMAIL_HOST`, `EMAIL_PORT` | Sender, mail server and port (587 without a setting). |
| `EMAIL_SECURITY` | `StartTls` (the default) or `Tls`, usually with port 465. Unencrypted email is refused. |
| `EMAIL_USERNAME`, `EMAIL_PASSWORD` | Sign-in at the mail server. |
| `PASSWORD_RESET_MINUTES` | How long a link to choose a password works: 5 to 1440, 60 without a setting. |
| `EMAIL_VERIFICATION` | `Invite` asks new accounts to confirm their address. `Required` also makes patients confirm before they can ask to be connected to a record. Nobody is kept from signing in. Start with `Invite`, see under **Users** that addresses get confirmed, then choose `Required`. |
| `MFA_KEY` | Lets staff protect their account with an authenticator app, under **My account**. See below. |
| `SESSION_STORE` | `Database` keeps people signed in when the web app restarts. See below. |

### Authenticator app

Make the key on the server and add it to `.env`. It encrypts what the apps are set up with:

```bash
echo "MFA_KEY=$(openssl rand -base64 32)" | sudo tee -a /opt/hospitalms/.env > /dev/null
```

Nothing changes for anybody until they set up the app themselves. Try it with one account first, and have two Admins.

- **Keep the key with your copy of `.env`.** If it is lost or replaced, codes of the app are refused. Recovery codes still work.
- Phone and recovery codes lost: another Admin opens the account under **Users** and removes the app.
- The only Admin is locked out: remove it on the server. The password stays.

```bash
sudo docker exec hospitalms-api-1 dotnet HospitalMS.API.dll --reset-second-factor USERNAME
```

- **Rollback:** a release from before this one does not ask for codes, so the password alone is enough while it runs.

### Sessions that survive a deploy

`SESSION_STORE=Database` keeps sessions in the database, encrypted with keys in the Docker volume `web-keys`. Cookies stay as they
are, sessions still end after an hour without use, and the API still refuses the sign-in of a deactivated account at once. A sign-in
lasts at most an hour either way. Everybody signs in once more when you switch.

**Rollback:** remove the setting and deploy; everybody signs in again. An earlier release ignores the table and the volume.
If you suspect that somebody copied the volume, delete its content and restart the web app: all stored sessions become useless.

## Notifications, emails and text messages

The release that adds them creates `Notifications`, `NotificationMutes`, `AppointmentReminders`, `OutboxMessages` and
`MessageTemplates`, and two columns in `Patients` (`NoEmails`, `NoSms`), when the API starts. Nothing existing is changed, and the
release before it runs on the same database. Notifications inside the application work at once.

**Nothing is sent to patients until both are true:** the server has the `EMAIL_...` settings above, and an Admin ticks the messages
under **Settings → Emails and text messages**. Before you tick anything:

1. Decide in the hospital which messages patients should get and whether they agreed to it. A tick on the patient's record says
   whether messages may go to them; **existing patients start with yes**, because the system does not know better.
2. Look at the words of each message. They never name the patient, the doctor or the reason, and cannot be made to.
3. Fill in the hospital's name and telephone number under **Settings**. Lines that need a missing one are left out.
4. Try it with a test patient that has your own address, then look at **Settings → Emails and text messages → Sent and failed**.

**What happens when the mail server is away.** Messages wait in the database, also when the API restarts, and are tried again after 1, 5 and
15 minutes, then 1, 3, 6 and 12 hours. After eight attempts, or when an appointment has begun, a message has failed. Failed ones are
counted under the bell of every Admin, who can try again or set them aside. A link for a new password is given up after an hour.
If the API stops at the very moment a message leaves, that message can arrive twice; it carries the same `Message-Id`.

**To stop everything** remove the ticks, or empty `EMAIL_PROVIDER` and deploy. Messages that wait are then sent only if email comes back
before they are too late.

**A copy of the database** (a test system, a recovery) still has the messages that waited when it was made. Never give a test system
the `EMAIL_...` settings of the hospital. After a recovery, messages from the hours before the backup can go out a second time.

**Text messages** need a provider, and none is built in. A programmer connects one by implementing `ISmsSender`
(`HospitalMS.Business/Sms/SmsSender.cs`); its key belongs in `.env` like the others.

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

## Refunds, credit notes and cashier shifts

The release that adds them creates `Refunds`, `PaymentAdjustments`, `CreditNotes`, `CreditNoteLines` and `CashierShifts` when the API
starts, new columns in `Invoices` and `Payments`, and triggers that refuse to change or delete recorded payments. No existing
amount is changed.

1. An Admin opens **Settings, Rules for money** and confirms who may approve and which payment methods exist. Until then only
   Admins approve, and never their own requests.
2. Open **Financial Reports**. A warning there names invoices whose totals do not agree with their payments. Look into them first.
3. Cashiers open a shift at `/finance/cashier`. This is voluntary until the rules demand it for cash.

New rules for invoices: one with payments can no longer be voided, so refund or reverse the payment first. Discount and tax cannot
be negative, and quantities start at 1.

**Rollback:** the previous release runs on the new schema. It does not know credit notes, so it shows too high a balance on credited
invoices and accepts payments up to that. Do not take payments on credited invoices while it runs. Refunds are part of
the paid amount it uses, and recorded payments, refunds and credit notes stay as they are.

## Payments in another currency

The release that adds them creates `ExchangeRates` and `ShiftCurrencyCash` and adds empty columns to `Payments` and `Refunds`.
No existing amount is changed, and nothing changes for hospitals that enter no rate.

1. An Admin chooses the hospital's own currency in **Settings**. Invoices and reports are in it.
2. Every day, someone from accounts enters the rate at `/finance/exchange-rates`. Without a rate for the day, only the hospital's
   currency is accepted.

**Rollback:** the previous release runs on the new schema, but counts cash in other currencies as if it were the hospital's, and
does not say in which currency a refund goes back. Close all cashier shifts and finish such refunds first.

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
