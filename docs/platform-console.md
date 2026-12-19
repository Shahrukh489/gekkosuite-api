# Platform console

GekkoSuite's own back office: the people who *run* GekkoSuite (not a client's staff) sign in at
`/platform` in the staff app, see every client organization's sales, usage and setup progress, and
onboard new clients. Built 2026-12-18 (migration `1_0_32`).

| URL (staff app) | What it is |
|---|---|
| `/platform/login` | Console sign-in (its own login, not a staff login) |
| `/platform/set-password?token=…` | One-time link that sets a console admin's password |
| `/platform` | Clients: platform totals, sales chart, every organization with its figures |
| `/platform/organizations/:id` | One client: figures, plan, sales by channel, stores, staff, setup checklist, console activity |
| `/platform/organizations/new` | Onboard a client |

## Who is a platform admin

A **`platform_admin`** row — deliberately *not* a `user_account` (see `auth.md`). It belongs to no
organization, holds no membership and no role. Why separate:

- A client's staff login can never be promoted into the console by a bug in role assignment, because
  the console doesn't use roles at all.
- A console login can never act *inside* a client's app: staff endpoints need a staff token, and a
  console token fails their signature, issuer and audience checks (and the other way round) — the same
  three-way split the dealer portal uses (`dealer-portal.md`, "Dealer authentication").

There is **no screen that creates a platform admin**. Only someone with database access can, with
`local/new-platform-admin.mjs` (locally) or `deploy/8-platform-admin.ps1` (production). Both print a
24-hour, single-use set-password link; re-running for the same email only issues a new link (the
recovery path for a forgotten password).

### Sign-in

| Rule | Value | Where |
|---|---|---|
| Token | HS256, own key derived from `JWT_SECRET` (or `PLATFORM_JWT_SECRET`), iss `gekkosuite-api-platform`, aud `gekkosuite-platform-console` | `PlatformJwtOptions` |
| Lifetime | 60 minutes, no refresh | |
| Live check | every request: admin exists, `is_active`, password unchanged since the token (credential stamp) | `PlatformAuthService.IsLiveAsync` |
| Lockout | 5 wrong passwords → locked 30 minutes | `PlatformAuthService` |
| Rate limit | 10 requests/minute/IP across login + set-password | `PlatformAuth.LoginRateLimitPolicy` |
| Password | 12–128 characters, not containing the email | |

Endpoints are marked `[PlatformAuthenticated]`; `AuthenticationMiddleware` skips its staff
organization check for them, as it does for dealer endpoints.

**Not built yet:** two-factor sign-in (TOTP). This login sees every client's figures, so it's the next
security step — see "Next steps".

## Reading across tenants without weakening RLS

The console never reads two organizations in one query, and adds **no RLS bypass**:

1. The organization list comes from the existing read-only `app.unscoped` path (`organization` was
   already open to it in `1_0_20`) — ids and names only.
2. Each organization's figures are then read with **that organization stamped** as
   `app.current_org`, exactly like the client's own screens. `PlatformService` runs these reads in
   parallel, at most 6 at a time so a long client list can't drain the connection pool.
3. Platform totals and the platform-wide sales chart are added up in `PlatformService`.

Onboarding writes the same way: the new organization's id is generated first and stamped, so every
row it inserts passes the ordinary tenant `WITH CHECK`.

The two platform tables (`platform_admin`, `platform_audit_log`) hold no tenant data and have no RLS;
`BaseRepository`'s `…PlatformAsync` helpers run with no tenant stamped, so a tenant table touched by
mistake there shows no rows and rejects writes (fails closed).

## What the figures mean

| Figure | Definition |
|---|---|
| Sales | Σ `sales_order.total` in the period, `VOIDED` excluded, both channels |
| In-store / dealer portal | the same split by `sales_order.channel` (`POS` / `DEALER_PORTAL`) |
| vs previous period | the same sum over the equally long period just before |
| Monthly bill / revenue | Σ ACTIVE subscriptions' `price_per_store` × live stores (`plans.md`); trials and cancelled ones count 0 |
| Staff active | staff with `user_account.last_login_at` in the period (new in `1_0_32`, so empty until people sign in) |
| Last dealer sign-in | `customer_contact.last_login_at` (new in `1_0_32`) |
| Setup chips / checklist | owner has set a password · products · more than one staff login · Stripe can take charges · EasyPost key · dealers · first order |

Periods: 7, 30, 90 or 365 days, by UTC calendar day. The chart buckets daily up to a month, weekly for
90 days and monthly for a year. Its two colours (in-store aqua, dealer violet; `--platform-pos` /
`--platform-dealer` in `index.css`) were checked for colour-blind separation in light and dark; light
mode's aqua is low-contrast, which is why the chart has a legend, tooltips and a table view.

`last_login_at` is recorded best-effort: a failure to stamp it never stops a staff or dealer sign-in.

## Onboarding a client

`POST /platform/organizations` creates, in **one transaction**: the organization (`ACTIVE`), its
default store, the owner (`is_org_owner`, password `'!'` so only the link works), an ORGANIZATION
membership with the built-in **Org Admin** role, and one subscription per chosen offering —
`TRIALING` with `trial_ends_at` when a trial was chosen (0–90 days), otherwise `ACTIVE` for a month.
Then the owner gets the ordinary staff set-password email (`STAFF_INVITE`, 48 hours,
`AccountSetupService.SendOwnerInviteAsync`). If email isn't configured or fails, the link is shown to
the admin once to pass on; the organization exists either way, and **Resend invite** on its page
issues a new link (older ones stop working).

Refused: an owner email that already has a staff login anywhere (logins are unique system-wide,
409), a plan that isn't a live `PLAN`, add-ons that aren't live `ADDON`s, bad country/currency codes.

Every onboarding and invite is written to `platform_audit_log` and shown on the client's
**Console activity** tab.

## API

| Method | Path | Auth |
|---|---|---|
| POST | `/platform/auth/login` | anonymous, rate-limited |
| GET | `/platform/auth/setup?token=` | anonymous, rate-limited |
| POST | `/platform/auth/set-password` | anonymous, rate-limited |
| GET | `/platform/auth/me` | platform |
| GET | `/platform/overview?days=` | platform |
| GET | `/platform/organizations/{id}?days=` | platform |
| GET | `/platform/offerings` | platform |
| POST | `/platform/organizations` | platform |
| POST | `/platform/organizations/{id}/owner-invite` | platform |

## Going live

1. Run `deploy/2-setup-database.ps1` (answer **n** at Lumen Labz) to apply `1_0_32`.
2. Deploy the API (`3-deploy-api.ps1`) and the apps (`4-deploy-apps.ps1`).
3. Run `deploy/8-platform-admin.ps1`, open the link it prints, choose a password, sign in at
   `https://app.<domain>/platform/login`.

## Next steps

- **Two-factor sign-in** for platform admins (TOTP) before adding anything that changes client data.
- Suspend / reactivate a client (`billing_status`, and a gate in `AuthenticationMiddleware`).
- Change a client's plan, add-ons and trial from its page.
- Read-only "view as client" for support, with a banner and an audit entry.
- Alerts: trials ending this week, clients with no sign-in for 14 days, failed Stripe webhooks.
