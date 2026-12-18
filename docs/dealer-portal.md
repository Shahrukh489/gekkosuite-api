# Dealer portal: a separate, external app for B2B ordering

A **new, standalone external application** — its own repo/deploy, its own login — that lets a dealer
(a B2B customer) browse a real catalog already in the system and place real orders against it, without
ever touching the internal staff app (`gekkosuite-ui`). Build order steps 1–6 are built (schema,
staff Dealers screens, dealer login, catalog + ordering, the portal app); step 7 is still open. The rest of this doc is the plan, in the same spirit as `docs/customers.md` and `docs/returns.md`. It leans directly on `docs/customers.md`'s
BUSINESS customer model — this feature is, in effect, the first real reason to build that model instead
of deferring it further.

Four architecture questions were resolved before writing this doc (recorded here so the "why" survives
independently of the conversation that decided them):

| Question | Decision | Why |
|---|---|---|
| App shape | A new, separate frontend app/repo, own login, calling the same backend API | External audience, can never accidentally expose staff-only screens; staff and dealer code stay fully separated |
| Who is a "dealer" / whose catalog do they see | The BUSINESS `customer_type` from `docs/customers.md`; each dealer has one **home store** and sees that store's real catalog/stock/price | Reuses planned schema instead of inventing a parallel one; keeps stock authoritative per-store, matching every other feature in this system (`CLAUDE.md`: stock and price always stay per-store) |
| What happens on submit | A real order, stock decrements immediately, same as a POS sale | Dealer sees live availability; no separate approval queue to build for v1 |
| Do dealer credentials live in `user_account` (the staff login table)? | No — a new credential lives on `customer_contact` instead | `user_account.email` is **globally unique** and `organization_id` is set once, immutable — a dealer who supplies more than one GekkoSuite organization couldn't have a second row. `is_org_owner`, `created_by_user_id`, and the "every user needs a membership" invariant are also staff-only concepts that don't apply to a dealer. `customer`/`customer_contact` have neither problem: `customer.email` is unique **per org**, and nothing on either table assumes staff RBAC |


## Where things stand today (what this builds on)

- **`docs/customers.md`'s B2B model is migrated (`1_0_11.sql`), together with this doc's schema
  additions** — `customer`, `customer_business_detail`, `customer_contact` (with `password_hash`),
  `customer.home_store_id`, and `sales_order.channel` / `customer_id` / `placed_by_contact_id`. Build-order
  steps 1–2 are done; nothing reads or writes these tables yet. The POS still uses the flat, B2C-only
  `store_customer`. The migration's header lists where it deviates from the sketch below.
- **`store_product` is the only place price/stock/cost live** (`docs/product.md`) — there is no org-wide
  price list. A dealer's price and available quantity have to come from one specific store's real rows,
  not a synthesized org-wide view.
- **`sales_order`** (`docs/database.md`) references `store_customer_id` (the B2C table) and
  `sold_by_user_id` (a staff `user_account`) — neither fits a dealer order, which is placed by a
  `customer_contact` on a B2B `customer`, by nobody on staff. This needs two new nullable columns, not a
  parallel order table — see [Schema additions](#schema-additions).
- **The entire auth system (`docs/auth.md`) is staff-only**: `user_account` → `membership` → `role` →
  `permission`. A dealer is not a user, holds no membership, and needs none of RBAC's flexibility — their
  action surface is small and fixed (browse their home store's catalog, place orders, see their own order
  history). Building a parallel RBAC pipeline for that would be over-engineering; see
  [Dealer authentication](#dealer-authentication) for the much smaller mechanism this actually needs.
- **There is no public-facing login anywhere in the system today.** Every account (staff, and even
  `store_customer`) is created by staff, never self-registered. This doc keeps that pattern — see
  [Open questions](#open-questions) — but a dealer's login is still the *first* credential-based front
  door this system exposes to the public internet, which raises the security bar (see
  [Security notes](#security-notes)).


## Schema additions

### 1. Migrate `docs/customers.md`'s B2B model, as designed

`customer`, `customer_business_detail`, `customer_contact`, exactly as that doc specifies. A dealer
*is* a `customer` row with `customer_type = 'BUSINESS'`; the people who log into the portal *are*
`customer_contact` rows on it. No changes to that doc's design — it already models "a company, bought
from by more than one person" correctly for this use case.

### 2. Fields this feature needs, beyond that sketch

```sql
-- Added to `customer` — only meaningful for a BUSINESS customer who orders through the portal. NULL for
-- an ordinary in-store B2B account that doesn't use self-service ordering at all.
ALTER TABLE customer ADD COLUMN home_store_id UUID REFERENCES store (store_id);

-- Added to `customer_contact` — this is what turns a contact from "a name and phone number staff can
-- call" into an actual login. Same hash-only pattern as user_account.password (docs/auth.md). NULL
-- means this contact has no portal access — see "Granting and revoking portal access" below.
ALTER TABLE customer_contact ADD COLUMN password_hash TEXT;

-- Added to `sales_order` — both NULL for a normal staff-rung sale. `channel` makes a dealer order
-- reportable/filterable without inferring it from "customer_id is set," which is more fragile.
CREATE TYPE sales_channel AS ENUM ('POS', 'DEALER_PORTAL');
ALTER TABLE sales_order ADD COLUMN channel sales_channel NOT NULL DEFAULT 'POS';
ALTER TABLE sales_order ADD COLUMN customer_id UUID REFERENCES customer (customer_id);
ALTER TABLE sales_order ADD COLUMN placed_by_contact_id UUID REFERENCES customer_contact (customer_contact_id);
```

**Why extend `sales_order` instead of a new `dealer_order` table:** a dealer order is a real sale against
real stock — it needs the exact same COMPLETED-status stock-decrement transaction `sales_order` already
has (`docs/product.md`'s stock-flow picture). A parallel table would mean a second stock-decrement code
path to keep in sync forever. Two nullable FKs plus an enum is cheaper than a second order pipeline, and
matches this repo's existing bias toward one canonical write path per effect (`CLAUDE.md`: simple over
flexible).

**Why `home_store_id` lives on `customer`, not somewhere else:** the decision above was that a dealer
orders against one store's real catalog/stock/price — `home_store_id` is what makes that store lookup a
plain FK read instead of "guess which store" logic scattered through the portal's endpoints.

**Why a column on `customer_contact`, not a new login table:** `docs/customers.md`'s own reasoning for
splitting `customer_business_detail` out applies in reverse here — *"one field doesn't earn a detail
table."* A credential is one field on a row that already exists to represent "one human who can act on
the account"; it doesn't need a table of its own any more than `user_account.password` needed one.

**Enforced invariant: only a BUSINESS customer's contacts may have a `password_hash`.** Nothing about
`customer_contact` structurally prevents setting one on an INDIVIDUAL customer's contact by mistake —
this has to be a real service-layer check (`CLAUDE.md`'s defense-in-depth pattern: service check first,
DB layer as backstop for what a plain `CHECK` can't express across two tables), enforced wherever portal
access is granted — see below — not left as an assumption that the UI will never offer the button on the
wrong customer type.


## Dealer authentication

Deliberately **not** staff auth reused, and deliberately **not** a new RBAC surface — a dealer's
authority is fixed and small enough that a role/permission engine would be solving a problem this
feature doesn't have.

- **Login**: `POST /dealer/auth/login` (email + password, checked against `customer_contact.password_hash`
  via the existing `PasswordHasher` util) issues a dealer-scoped JWT. Same "thin token, resolve live"
  shape as staff auth (`AuthService.IssueAccessToken`): the token carries only `customerContactId`; the
  contact's `customer_id`/`organization_id`/`home_store_id` are looked up fresh on every request, exactly
  like a staff token's `organizationId` is today (`docs/auth.md`: *"roles/permissions are never cached in
  the JWT... runs live on every request"* — the same principle, just with less to resolve).
- **One email, several suppliers** (`1_0_16.sql`, 2026-12-13): a portal login email is unique **per
  organization** (`customer_contact_one_portal_login_per_org_email`), not system-wide, so a person who buys
  from two organizations can have a login at each. Sign-in checks the password against each of the
  email's live logins. One match → token. Several matches → the 200 lists those organizations (name +
  the dealer business) instead of a token, and the portal asks "Choose a supplier" and sends the choice
  back as `organizationId`. No match → the usual 401, and only then is a failed attempt counted against
  each of the email's logins, so using your real password for supplier A never edges supplier B's login
  towards a lockout. Organization names are only ever shown after a correct password. Known trade-off:
  response time grows with the number of logins an email has (one Argon2id check each), which hints at
  that count; with a handful of suppliers per person this was judged acceptable.
- **Separate issuer/audience** from the staff token (e.g. `gekkosuite-dealer-clients`), so a dealer token
  can never be replayed against a staff endpoint or vice versa, even if both are HMAC-signed with related
  secrets. This is a hard requirement, not a nice-to-have, the moment a second public-facing token type
  exists.
- **No membership, no role, no permission table involved.** A `[DealerAuthenticated]` guard (parallel to
  `[HasPermission]`, but with nothing to parametrize) is enough: authenticated dealer contacts can (a)
  read their own `customer`/`home_store_id`'s catalog, (b) place and read their own orders, and nothing
  else. If a second dealer-facing action ever needs its own gate (e.g. "only the primary contact can view
  invoices"), that's a plain `if (!contact.IsPrimary)` check in the service — still not RBAC.
- **RLS stays exactly as it is today.** The dealer pipeline is a new *authentication* front door, not a
  new *authorization* engine — every dealer request still resolves a real `organizationId`/`storeId`
  server-side and stamps them via `BaseRepository`'s existing `SET LOCAL app.current_org` /
  `app.current_store`, the same as any staff request.


## Granting and revoking portal access

The staff-side half of dealer auth — how a `customer_contact` goes from "a name staff can call" to
"someone who can log into the portal." Reuses the exact mechanism already built for staff users
(`CreateOrganizationUserRequest` → `CreateUserResponse`) instead of inventing a second one:

1. From a BUSINESS customer's contact, in the internal app, staff click **"Send invite"** (the Dealers
   screen).
2. The service checks `customer.customer_type == 'BUSINESS'` (`BadRequestException` otherwise — the
   enforced invariant above) and writes the hash of a random password nobody ever sees to
   `customer_contact.password_hash` — that is what "has portal access" means, but nobody can sign in with it.
3. `AccountSetupService` emails the dealer a **one-time set-password link** (`1_0_13.sql`'s
   `account_setup_token`: only a SHA-256 of the link's secret is stored; single use; 48-hour expiry; a newer
   link voids older ones). Same flow as new staff users. If the email can't be sent, the staff response
   carries the link instead, to pass on by hand — the only time it's ever shown.
4. The dealer opens the link in the portal (`/set-password`), chooses a password, and signs in with it.

**Revoke** is the mirror action: null out `password_hash`. There's no separate `is_portal_active` flag —
`password_hash IS NOT NULL` *is* "has portal access," so there's nothing that could drift out of sync
with a boolean; a revoked contact's outstanding links stop working too. **Reset** (granting again) swaps
in a new random hash — ending the dealer's sessions at once via the credential stamp — and emails a new link.

Email delivery: the `Email` config section (`EmailOptions`) — `Smtp` in production (any provider; password
in `EMAIL_SMTP_PASSWORD`), `PickupDirectory` in development (messages written to `local/mail-outbox` as .eml
files, never sent). Deferred: a self-service "forgot password" link on the sign-in pages (today staff send
a new link).


## Ordering flow

1. **Browse**: `GET /dealer/catalog` returns the dealer's `home_store_id`'s active, in-stock
   `store_product` rows — name, sku, price, stock, image if any. No `cost` field (margin is never
   client-exposed anywhere in this system, and doubly not to an external party).
2. **Submit**: `POST /dealer/orders` — cart of `{ storeProductId, quantity }` lines. Reuses the same
   validate-against-live-catalog → price/tax server-side → write order + decrement stock in one
   transaction shape `OrderService.CreateOrderAsync` already implements for a POS sale, just entered from
   a dealer JWT instead of a staff one, and stamping `channel = 'DEALER_PORTAL'`,
   `customer_id`/`placed_by_contact_id` instead of `sold_by_user_id`.
3. **Track**: `GET /dealer/orders` / `GET /dealer/orders/{orderId}` — the dealer's own orders only, newest
   first, same shape as a receipt.

**Not built in v1, called out explicitly:**
- **Dealer-specific pricing.** The dealer pays the home store's real `store_product.price` — no wholesale
  tier, no per-dealer discount. "Dealer" often implies wholesale pricing in other systems; this doc
  deliberately does not assume that silently. If tiered/wholesale pricing is wanted, it's a real,
  separate pricing-model feature (a price list keyed by customer or customer tier) layered on top of this,
  not an extra column here.
- **A fulfillment/shipping status lifecycle.** `sales_order.status` stays `OPEN | COMPLETED | VOIDED` as
  it is today — a submitted dealer order goes straight to `COMPLETED` (per the "stock decrements
  immediately" decision). Packing/shipping/tracking a physical order after the fact is a real, separate
  feature (`shipped_at`, `tracking_number`, maybe its own status enum) if/when the business needs it
  tracked in-system rather than through whatever shipping tool they already use.


## Price tiers

Built 2026-12-13 (`1_0_15.sql`, `PriceTierController` / `PriceTierService` / `PriceTierRepository`, staff
**Price tiers** screens). Asked for so that a supplier like Lumen Labz, whose inventory has a cost but no
list price, can sell to dealers at different margins.

| Piece | What it is |
|---|---|
| `price_tier` | Per org: a name ("Gold") and a markup over cost (25 = cost + 25%). |
| `price_tier_product` | Optional per-product override price on a tier. Per `store_product`, because price and cost are per store. |
| `customer.price_tier_id` | The dealer's tier, picked on the dealer form. NULL = no tier. |

What a dealer pays for a product, worked out the same way in the catalog, at order time and on the staff
tier screen:

1. the tier's override for that product, if set;
2. otherwise cost × (1 + markup / 100), rounded to cents, if the product has a cost above $0;
3. otherwise the store's own price.

A product whose result is $0 is not offered at all — e.g. Lumen Labz items with $0 cost and no override,
or anything for a dealer with no tier when the store price is $0.

**Why markup on cost, not a discount off the store price:** Lumen Labz has no list price, only cost, and the
smoke-shop export also carries cost, so one rule covers both. A "% off retail" basis can be added as a
second tier type if a business needs it.

Managing tiers reuses the dealer permissions (`business_customer:list` / `read` to view, `edit` to change)
rather than adding new ones. Triggers stop a tier from pricing another org's product or being put on
another org's dealer; the service checks first with a clear message. A tier with dealers on it can't be
deleted. Staff see cost on the tier screen; the dealer endpoints never return it.


## Security notes

These are the parts that bite if skipped, not nice-to-haves — same framing as `docs/customers.md`'s
Compliance section:

- **This is the system's first public-facing login.** `docs/auth.md`'s existing "Security Review Notes"
  already flag password hashing, brute-force protection, and MFA as unresolved for staff login, where the
  blast radius of a compromised account is at least bounded by RBAC. A dealer login has no such ceiling to
  fall back on if login itself is weak — rate-limiting and lockout on `/dealer/auth/login` are not
  optional for v1, even if they're still deferred for staff login.
- **IDOR is the whole risk surface.** Every dealer endpoint's only real security property is "never
  return or accept another dealer's `customerId`/`storeProductId`/`orderId`." Because there's no
  permission check doing this implicitly (unlike staff endpoints, where `[HasPermission]` plus RLS both
  backstop it), each dealer service method must explicitly scope every query by the JWT-resolved
  `customerId` — never a client-supplied one. Worth a dedicated review pass before this ships, not an
  assumption that "it's scoped because the query has a WHERE clause somewhere."
- **Never expose `cost`, other dealers' orders, or another store's data** through the catalog or order
  endpoints, even indirectly (e.g. a stack trace, a verbose 404 that reveals an order exists but isn't
  theirs). Convention elsewhere in this API — another tenant's resource is a 404, not a 403
  (`CLAUDE.md`) — applies the same way here: a dealer requesting an order that isn't theirs should look
  identical to one that doesn't exist.


## Open questions

1. **Self-signup, or staff-provisioned accounts?** Every account in this system today (staff, even
   `store_customer`) is created by staff, never self-registered. I'd default a dealer account the same
   way — a Manager/Org Admin creates the `customer` (BUSINESS) + its first `customer_contact` + a
   one-time temporary password, mirroring `CreateOrganizationUserRequest`'s existing pattern — rather than
   a public "sign up as a dealer" form. Safer default (no fake/spam accounts to moderate), but flagging
   since "portal" sometimes implies self-service registration too.
2. **Can a dealer's `home_store_id` change after creation?** Assumed stable for v1 — changing which
   store's catalog/stock/price a dealer sees mid-relationship is an admin action deferred until there's a
   real request for it, not designed now.
3. **Multiple contacts on one dealer ordering concurrently** — no new locking beyond what already exists:
   `store_product.stock` is a plain row `UPDATE`, and concurrent decrements are already a pre-existing
   consideration for POS sales, not something this feature introduces.
4. **Does a dealer need visibility into invoices/billing terms** (`customer_business_detail.billing_terms`,
   `credit_limit`) from `docs/customers.md`, or is that staff-only for now? Leaning staff-only for v1 —
   real AR/invoicing is already flagged as its own deferred feature in that doc.


## Build order

1. ~~Migrate `docs/customers.md`'s `customer` / `customer_business_detail` / `customer_contact` for real —
   this feature is the reason to finally do it.~~ Done in `1_0_11.sql`.
2. ~~Add this doc's own fields on top: `customer.home_store_id`, `customer_contact.password_hash`,
   `sales_order.channel` / `customer_id` / `placed_by_contact_id`.~~ Done in `1_0_11.sql`, including DB
   triggers backing the BUSINESS-only portal-access invariant (the service check is `BusinessCustomerService`, step 3).
3. ~~Staff-side: the "grant/revoke portal access" action on a `customer_contact` (org/store internal UI —
   wherever staff manage BUSINESS customers), enforcing the BUSINESS-only invariant and issuing the
   one-time temporary password.~~ Done: `BusinessCustomerController` (`/organization/business-customers`,
   org-scoped) and the staff app's **Dealers** screens. Gated by `business_customer:list` / `read` /
   `create` / `edit`, plus `business_customer:portal_access` (elevated) for grant, reset and revoke.
   Deactivating a dealer or a contact revokes the affected portal logins in the same transaction.
4. ~~Dealer auth: `POST /dealer/auth/login`, the dealer JWT (separate issuer/audience), and the
   `[DealerAuthenticated]` guard.~~ Done: `DealerAuthController` (`POST /dealer/auth/login`,
   `GET /dealer/me`), `DealerAuthService`, and a second bearer scheme (`DealerAuth.Scheme`) whose key —
   derived from the staff secret, or `DEALER_JWT_SECRET` — issuer and audience all differ from staff
   tokens. The token carries only the contact id and a credential stamp; the contact, dealer and org are
   re-read on every request, so revoking, resetting the password, or deactivating ends sessions at once.
   Step 7's login protections are in too: 10 attempts/min per IP, and a 15-minute lock after 5 wrong
   passwords (`1_0_12.sql`); every failure is the same 401. Still open from step 7: the IDOR review, which
   only becomes meaningful once step 5's dealer endpoints exist.
5. ~~Backend: `DealerController` / `IDealerService` / `DealerService` / repository methods — home-store
   catalog read, order submit (reusing the existing sale-completion transaction), own-order history.~~
   Done 2026-12-13: `GET /dealer/catalog`, `POST /dealer/orders`, `GET /dealer/orders[/{orderId}]`
   (`DealerController`, `DealerService`, `DealerRepository`). Decisions made while building it:
   - **Home store only** (option A in `docs/next-steps.md` §1): the catalog is the home store's active
     items that are in stock or not stock-counted; no home store = empty catalog, and orders are refused.
   - **Billed on account**: a new `payment_method` value `ACCOUNT` (`1_0_14.sql`), one
     `sales_order_payment` row for the total. The POS rejects it. Register sessions count POS sales only.
   - **No overselling from the portal**: unlike the POS, a line over the store's stock is a 400 (checked
     before the write, so two simultaneous orders could still oversell a little; negative stock is
     allowed by design anyway).
   - **Tax** as at the POS, unless the dealer's `tax_exempt` is set and not past
     `tax_exemption_expires_at`.
   - **Not enforced yet**: `credit_limit` and `purchase_order_required` — there's no account-balance
     ledger to check a limit against.
   - Staff Receipts show dealer orders with a "Dealer" badge and the dealer's name (`OrderDto.channel` /
     `dealerName`).
6. New frontend app (name/repo TBD): login, catalog, cart, order history/detail. Can reuse
   `gekkosuite-ui`'s stack (shadcn + Tailwind + RTK Query) for speed even though it's a separate
   codebase — no reason to pick a different stack just because the repo is different.
   Done 2026-12-13: the app is `gekkosuite-dealer-portal`; sign-in, catalog, cart and orders all call
   the real API (`src/lib/dealer-client.ts`), and any 401 returns to sign-in.
7. Security pass before launch: rate-limit/lockout on dealer login, and an explicit IDOR review of every
   dealer-scoped query. **IDOR review done 2026-12-13** (below); **Row-Level Security done 2026-12-14**
   (`1_0_20.sql`, `docs/database.md` "Row-Level Security"); forwarded headers and self-service "Forgot
   password?" (`1_0_21`) done the same day. **Step 7 is complete** (`docs/next-steps.md` §4, §6).

### IDOR review (2026-12-13)

Every endpoint a dealer can reach (`/dealer/me`, `/catalog`, `POST /orders`, `/orders`, `/orders/{id}`,
`/orders/{id}/invoice`) plus the public ones (`/dealer/auth/login`, set-password, the logo) and the staff
screens that configure dealers (`BusinessCustomerController`, `PriceTierController`) were read query by query.

| Check | Result |
|---|---|
| Where identity comes from | Only the token's contact id is read; dealer, org, store and tier are re-read from the DB each request (`ResolveLiveClaimsAsync`, then each service calls `GetPortalLoginByIdAsync`). No route or body carries an org, dealer or store id. |
| Catalog / order pricing | Filtered by `store_id` = home store **and** `organization_id`; tier joined on the same org; prices and tax recomputed server-side. Another org's product id → 400. |
| Order list / detail / invoice | `customer_id` + `organization_id` + `channel = 'DEALER_PORTAL'`. Same-org other dealer, other-org dealer, POS order → 404. |
| Staff dealer screens | Every query scoped by `organization_id` (contacts also by `customer_id`); home store and tier checked in the service and by triggers (`1_0_11`, `1_0_15`). |
| Tokens | Staff ↔ dealer tokens rejected on each other's endpoints; a payload edited to another contact, and `alg: none`, → 401. |

Tested live with 13 requests (all as expected). **One bug found and fixed:** the "no overselling from the
portal" check ran *before* the store's checkout lock, so two dealers ordering the last units at the same
moment could both succeed. `CreateOrderDto.RejectOversell` now repeats the check under the lock in
`OrderRepository.CreateOrderAsync` and writes nothing if stock ran out; the dealer gets "just sold out".
Verified with two simultaneous orders for the last unit: one placed, one refused. Register sales are
unchanged (overselling stays allowed there).

Minor, left as they are: sign-in time grows with how many organizations an email has a portal login at, so
timing could hint that an email is a login at more than one supplier (never *whether* it exists); dealer
endpoints after sign-in aren't rate-limited.


## Review and confirmation (2026-12-16)

Placing an order is two steps in the portal, so nothing after the click is a surprise.

| Step | What the dealer sees | Built on |
|---|---|---|
| **Review order** (dialog from the cart) | Every line repriced, subtotal, tax (or "exempt") and total; one sentence on what happens next (billed to the account with its terms, paid by card now for pay-first dealers, or sent for approval when over the credit limit); an optional **PO number** (up to 50 characters, printed on the invoice) and **note to the supplier** (up to 1,000) | `POST /dealer/orders/preview`: the same checks and pricing as placing (`DealerService.PriceCartAsync`), nothing saved, no stock taken |
| **Confirmation** (top of the order page, `?placed=1`, or after paying) | The order went through, the invoice number and where it was emailed, the due date, the PO number; Pay now / View invoice / Continue shopping | The order and the dealer's account |

`1_0_25.sql` adds `sales_order.purchase_order_number` and `dealer_note` (dealer-portal orders only). A dealer whose
`customer_business_detail.purchase_order_required` is set can't place an order without a PO number: the review
marks it required, and `POST /dealer/orders` refuses it with a 400 either way.

Also in the portal (no API change): the cart is kept in the browser per login and checked against the catalog when
it loads (`src/lib/cart.ts`); **Order again** puts a past order's items in the cart at today's prices and stock
(`src/lib/reorder.ts`); cart quantities can be typed, capped at stock.
