# Deployment

Every push to `main` runs the tests, builds the images on GitHub, and deploys them to the server
(`.github/workflows/deploy.yml`). The first run also sets the server up: it installs Docker,
generates the database password and JWT secret, and gets an HTTPS certificate.

## Setup

In GitHub, open **Settings → Secrets and variables → Actions**.

| Kind | Name | Value |
| --- | --- | --- |
| Secret | `SERVER_PASSWORD` | SSH password of the server |
| Secret | `SITE_PASSWORD` | A password you choose. The browser asks for it before showing the site. No `"` or `\`. |
| Secret, optional | `SERVER_SSH_KEY` | Private key to use instead of the password (recommended) |
| Variable, recommended | `SERVER_KNOWN_HOSTS` | Server identity, printed as a warning by the first run |
| Variable, optional | `SERVER_HOST`, `SERVER_USER` | Default `139.84.232.29`, `root` |
| Variable, optional | `SITE_ADDRESS` | Your domain, once its DNS points to the server. Default `139-84-232-29.sslip.io` |
| Variable, optional | `SITE_USER` | User name for the browser prompt. Default `hospital` |

Then push to `main`, or run **Actions → Deploy → Run workflow**.
Ports 22, 80 and 443 must be open in the hosting provider's firewall.

## First login

Open the site, pass the browser prompt, and create the first account at `/auth/register` with the
Admin role.

**Keep the browser prompt.** Registration currently lets anyone who reaches the page create an account
with any role, including Admin. Remove `import gate.caddy` only after that is fixed.

## On the server

Everything is in `/opt/hospitalms`.

- `.env` holds the generated secrets. Keep a copy somewhere safe: the database cannot be opened without it.
- `backups/` holds a database dump from before each of the last 7 deploys. These are on the same
  disk and do not include uploaded files, so they do not replace off-server backups.
- Logs: `docker logs hospitalms-api-1` (or `-web-1`, `-caddy-1`, `-postgres-1`).
- A release that does not become healthy is rolled back to the previous images. The database is not
  rolled back.
- Users have to sign in again after each deploy, because sessions are kept in memory.
