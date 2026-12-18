# Next steps: dealer portal, invites, and going live

Where the dealer-portal / B2B work stopped, and what's left — in order. Written 2026-12-12. Companion to
`docs/dealer-portal.md` (whose **Build order** tracks steps 1–7) and `docs/b2b.md`; general backlog items
stay in `todo.txt`.


## Where things stand

Built and tested on the local stack (nothing is deployed, and none of it is committed yet):

| Area | What exists | Where |
|---|---|---|
| B2B customer schema | `customer`, `customer_business_detail`, `customer_contact`, `sales_order.channel` / `customer_id` / `placed_by_contact_id`, with triggers for the BUSINESS-only and same-org rules | `1_0_11.sql` |
| Staff **Dealers** screens | Create/edit dealers and contacts; send / reset / revoke portal access | `BusinessCustomerController`, `gekkosuite-ui/src/pages/organization/dealer/` |
| Dealer login | `POST /dealer/auth/login`, `GET /dealer/me`, separate token key/issuer/audience, live re-check every request, 5-strike / 15-minute lockout, 10/min per-IP limit | `DealerAuthController`, `DealerAuthService`, `1_0_12.sql` |
| Invite emails | One-time set-password links (48h, single use) for new staff users and dealer contacts; "Send password link" on a user's page; `/set-password` pages in both apps | `AccountSetupService`, `AccountSetupController`, `1_0_13.sql` |
| Dealer catalog + orders | Home-store catalog, orders billed on account (`ACCOUNT` payment method), own-order history; dealer orders labelled in staff Receipts and kept out of register sessions | `DealerController`, `DealerService`, `DealerRepository`, `1_0_14.sql` |
| Dealer portal app | Fully on the real API (sign-in, catalog, cart, orders); any 401 → back to sign-in | `gekkosuite-dealer-portal` |


## 1. ~~Decide first: which catalog does a dealer order from?~~ Decided 2026-12-13: **A, home store**

Built that way (§2). Kept for the record:

| Option | What the dealer sees | Price comes from | Source |
|---|---|---|---|
| **A. Home store** | One store's live catalog (the dealer's `home_store_id`) | That store's `store_product.price` | `docs/dealer-portal.md` |
| **B. Dealer catalog** | One dealer-facing catalog; each line shows which stores have stock, and the dealer picks one | The dealer listing (an ONLINE store), not the fulfilling store | `docs/b2b.md` §3, and the current mock portal UI |

A is smaller and is what the schema/login were built toward. B needs `docs/b2b.md`'s ONLINE-store listing
and a pricing exception in `OrderService.CreateOrderAsync`. **Tier pricing** (below) fits either, but
must be decided at the same time.


## 2. ~~Dealer catalog + ordering API (Build order step 5)~~ Done 2026-12-13

See `docs/dealer-portal.md`, Build order step 5, for what was decided while building it. Still open:
enforcing `credit_limit` / `purchase_order_required` (needs an account-balance ledger), and a PO-number
field on dealer orders. The original plan:

- `GET /dealer/catalog` — active, in-stock products for the option chosen above. Never `cost`.
- `POST /dealer/orders` — reuse `OrderService.CreateOrderAsync`'s validate → price server-side → write order
  + decrement stock transaction; stamp `channel = 'DEALER_PORTAL'`, `customer_id`, `placed_by_contact_id`
  instead of `sold_by_user_id`. Decide how a dealer pays (probably on account: `billing_terms`,
  `credit_limit`, `purchase_order_required` already exist on `customer_business_detail`).
- `GET /dealer/orders`, `GET /dealer/orders/{orderId}` — the dealer's own orders only.
- Every query scoped by the **customer resolved from the token** (`DealerAuth.CustomerIdClaim`), never a
  client-supplied id; another dealer's order is a 404. All endpoints `[DealerAuthenticated]`.
- Show dealer orders to staff (receipts/dashboard) — filter or badge by `channel`.

## 3. ~~Wire the dealer portal to the real API (step 6)~~ Done 2026-12-13, except as noted

- ~~`login` / `getSession` / `logout`, token storage, 401 → sign-in~~ — done 2026-12-13. `apiFetch` in
  `dealer-client.ts` adds the token and handles 401; reuse it for the calls below.
- Replace the mock `getCatalog` / `submitOrder` / `getOrders` / `getOrder` with calls to `/dealer/*` (the
  page components shouldn't need to change — the types were shaped for this).
- **Still to do:** retire the mock catalogs deliberately — nothing reads them any more: `public/data/catalog.json` (smoke-shop CSV) and the Lumen Labz
  tier files (`scripts/build-*.mjs`). Keep the scripts only if they become import tools.
- ~~Add a "Forgot password?" link on the portal sign-in~~ — done 2026-12-14 (see §6).

## 4. Security pass before any dealer uses it (step 7)

- ~~**IDOR review** of every `/dealer/*` query~~ — done 2026-12-13, no leaks; fixed a race that let two
  simultaneous dealer orders oversell (`docs/dealer-portal.md`, "IDOR review").
- ~~**Row-Level Security**~~ — done 2026-12-14 (`1_0_20.sql`, `docs/database.md` "Row-Level Security"):
  org-scoped policies on all 33 tenant tables, child tables carry their own `organization_id`, the API
  connects as the non-owner `gekkosuite_app` role. Tested: cross-org reads return nothing, cross-org writes
  are refused, every staff/dealer GET and a dealer order work. Test order **1068** (Priya, 2026-12-14) left.
- ~~Forwarded headers behind a proxy~~ — done 2026-12-14: `UseForwardedHeaders` first in `Program.cs`, driven by
  the `ForwardedHeaders` config section (`KnownProxies`, `KnownNetworks`, `TrustAllProxies`, `ForwardLimit`).
  Default trusts loopback only, so a client can't pick its own IP. **Step 7 is now complete.**

## 5. Data needed in GekkoSuite

- ~~**Real stores and products.**~~ **Dropped 2026-12-14 (user's choice):** Lumen Labz's own product PDF,
  already imported (below), is the catalog; the 31-store `reference_store_data/product-export.csv` won't be
  imported. Kept for the record: local GekkoSuite only has sample stores (Downtown, Online, Westside). The real
  31 locations and ~18k products exist only in `reference_store_data/product-export.csv`. A dealer can only
  see a real store's catalog once that store and its `store_product` rows are imported — needs an import
  tool (map CSV columns → `store` / `product` / `store_product`; stock per outlet column; drop cost from
  anything dealer-facing).
- **Lumen Labz** — done locally 2026-12-13 as its **own organization** (decided by the user):
  `local/seed-lumen-labz.mjs` creates the org, its "Lumen Labz Warehouse" store, an Org Admin
  `admin@lumenlabz.test` (password set through a printed set-password link) and imports the 96 products
  from `gekkosuite-dealer-portal/docs/lumen-inventory.csv` (stock code as the name — the PDF transcription has
  no names; store price $0, cost from the PDF). Re-running updates stock and cost and issues a fresh link.
  For a real database this needs a proper org-onboarding path; there is no "create organization" feature.
- **Tier pricing** — built 2026-12-13, see `docs/dealer-portal.md`, "Price tiers". The tiers themselves
  (names, markups, overrides) are for the user to set up in each org; the mock's 25/40/60% were never
  confirmed.

## 6. Smaller follow-ups

- ~~**Self-service "Forgot password?"**~~ — done 2026-12-14 (`1_0_21.sql`): `POST /account/forgot-password`
  (`AccountSetupController`) issues `STAFF_RESET` / `DEALER_RESET` links (1 hour, same `/set-password` pages,
  which say "Choose a new password"). Always 202 with one message, and the lookup + email run after the response,
  so neither the answer nor its timing reveals an account. Limits: 5/min per IP, 3 links per account per hour
  (checked under a row lock — simultaneous requests can't slip past). A dealer with logins at several suppliers
  gets one email each. Not done: staff sessions aren't revoked when a staff password is reset (dealer tokens are,
  via the credential stamp).
- **Untested path:** the invite fallback when an email can't be sent (staff see the one-time link). Test by
  setting `Email:Mode` to `Disabled` and creating a user.
- **Sessions expire after 60 minutes** for staff and dealers, with no refresh token. The staff app now
  redirects to sign-in on 401; a refresh flow would avoid hourly sign-outs.
- **Org Admin has no `order:refund`**, so Returns is hidden for org admins (only Managers have it). Decide
  whether Org Admin should get it (`local/mock_data.sql` + DB).
- **Demo mode is easy to mistake for real data** (staff login page "Demo →" buttons): unmocked pages 404 and
  writes don't save. Consider an always-visible "Demo mode" banner and a "not available in demo" message.
- **CLAUDE.md points to a "Security Review Notes" section in `docs/auth.md` that doesn't exist** — add it or
  fix the reference.
- Staff UI has 10 pre-existing TypeScript errors (unused imports/variables) — `npx tsc -b --noEmit`.

## 7. Going-live checklist

**Superseded by the operator runbook `handouts/GekkoSuite-Azure-Hosting-Guide.pdf` (v2.0, source
`handouts/src/azure-guide.html`, 2026-12-17)**, which has every command. Done in code on 2026-12-17 (branch
`ss/azure-prep`): all migrations rehearsed on an empty database (fixed `1_0_2` and the runner's script order); roles,
permissions and the plan catalog moved into migration `1_0_31` (no separate prod seed); staff app builds; both front
ends read `VITE_API_URL`; `staticwebapp.config.json`; portal build strips `public/data/`; `/health`; dev settings
excluded from publish; store return addresses (Shipping labels → Return addresses). The list below is kept for history.

1. **Migrations** `1_0_11` to `1_0_21` on the real database (`1_0_21` forgot-password; `1_0_20` Row-Level Security: afterwards give the
   `gekkosuite_app` role a login and point the API's connection string at it, see `docs/database.md`; `1_0_17` organization logo, `docs/branding.md`; `1_0_18` dealer accounts and `1_0_19` credit-limit approval, `docs/accounts-receivable.md`) — with the migration runner
   (`tools/GekkoSuite.Database`). Note the local DB was built by pasting SQL, so its `schemaversions` journal
   is empty; don't run the runner against it.
2. **Permissions** — the new `business_customer:list/read/create/edit/portal_access` rows
   (`30000000-…-033` to `-037`), `organization:edit` (`-038`, logo upload), `business_customer:record_payment` (`-039`), `business_customer:approve_order` (`-040`) and their Org Admin grants live
   only in `local/mock_data.sql`; add them to the real database's seed data.
   **Linux hosting:** keep the `SkiaSharp.NativeAssets.Linux.NoDependencies` package (logo processing).
3. **Email** — choose an SMTP provider; set `Email:Mode=Smtp`, `SmtpHost`, `SmtpPort`, `SmtpUsername`,
   `FromAddress`, `StaffAppUrl`, `DealerPortalUrl`; put the password in `EMAIL_SMTP_PASSWORD`. Verify the
   From domain with the provider (SPF/DKIM) or invites land in spam.
4. **Secrets** — `JWT_SECRET`; optionally a separate `DEALER_JWT_SECRET` (otherwise derived from
   `JWT_SECRET`). `SECRETS_ENCRYPTION_KEY` (32 random bytes, base64) encrypts clients' EasyPost keys
   (`docs/easypost.md`); generate it once, keep it in Key Vault and never rotate it casually: changing it makes
   every saved key unreadable. Migrations `1_0_27` (EasyPost connection), `1_0_28` (dealer shipping addresses,
   order ship-to) and `1_0_29` (labels on shipments) go with it. Every store that ships needs a full address.
5. **CORS** — production origins for the staff app and dealer portal in `Cors:AllowedOrigins`.
   **Forwarded headers** — set `ForwardedHeaders` for the host (`Program.cs` comment): the proxy's IPs/ranges, or
   `TrustAllProxies: true` only if the API can't be reached except through the proxy. Without it, every user
   shares the proxy's IP and the login rate limits lock everyone out together.
6. **Dealer portal** — `VITE_API_URL` pointing at the real API.
7. **Commit the work** — it's all uncommitted in `gekkosuite-api` and `gekkosuite-ui`, and
   `gekkosuite-dealer-portal` isn't a git repo yet. **Don't commit** `gekkosuite-dealer-portal/docs/lumen-inventory.csv`
   (contains cost prices), `docs/example_invoice.pdf` (a real customer's invoices) or anything in `public/data/`
   (gitignored, real business data).

## Local test data left on purpose

- Dealer **Northwind Distributors** (home store Downtown, Net 30, $5,000 credit) with contact **Priya Patel**
  — portal access currently revoked; grant it from the Dealers screen to try the invite flow.
- Sales orders **1057** and **1058** ($4.06 each) from testing the POS checkout fix.
- Invite emails in `local/mail-outbox` (gitignored).
- Organization **Lumen Labz** (ids `a1000000-…`) from `local/seed-lumen-labz.mjs`: 96 products, no dealers or
  tiers yet.
- Priya Patel's portal access is granted again (2026-12-13) and dealer orders **1061**, **1062** (invoice-email test) **1063** (oversell race test; Espresso Beans stock put back to 1) **1064** (accounts test), **1065** (approved) and **1066**/**1067** (declined) from the credit-limit test, all 2026-12-13, at Downtown exist; invoices are unpaid (test payments were removed) and Northwind's credit limit is back at $5,000.
