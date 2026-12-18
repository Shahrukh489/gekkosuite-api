# EasyPost: buy shipping labels from GekkoSuite (plan)

Planned 2026-12-17. **Built so far: connecting by API key (`1_0_27`), dealer shipping addresses (`1_0_28`) and buying,
printing and voiding labels (`1_0_29`)**, see the "Built" sections; live tracking is still plan. Builds on the manual shipment tracker (`docs/shipments.md`, `1_0_26`): today
staff buy a label somewhere else and type the carrier and tracking number in. With EasyPost they would **buy the
label on the order page**, and the shipment, tracking number and dealer email would happen by themselves. Later,
EasyPost tells us when a package is in transit or delivered.

EasyPost is a shipping API: one integration gives rates and labels for USPS, UPS, FedEx, DHL and about 100 other
carriers, plus address checks and package tracking. Unlike Pirate Ship (no public API, spreadsheets only), it can be
driven entirely from our code.


## The handoff model: each client gets its own EasyPost account, paid by them

Same principle as Stripe (`docs/accounts-receivable.md`, the Stripe Connect decision): **GekkoSuite never pays for a
client's postage and never holds their money.** The client pays EasyPost directly; we only hold a key that lets us
buy labels for them.

| Option | How it works | Verdict |
|---|---|---|
| **A. Referral customer (sub-account) under a GekkoSuite partner account** | GekkoSuite has one EasyPost partner account. When a client turns shipping on, we call `POST /v2/referral_customers` with our partner key; EasyPost creates an EasyPost account for the client and returns **its** API keys. The client adds their own card or bank account on an EasyPost-hosted page. Postage and EasyPost fees are charged to the client's wallet, not ours | **Recommended.** One-click setup for the client, no EasyPost signup for them, nothing billed to us. Needs EasyPost **sales approval** first (the referral-customer API is enabled on request; it's free) |
| **B. Client brings their own EasyPost account** | Client signs up at easypost.com and pastes their production API key into GekkoSuite | **Fallback** if EasyPost won't enable A, or for a client who already has EasyPost. Works the same once we have the key |
| C. One GekkoSuite EasyPost account for everyone | We buy every client's labels on our card and re-bill them | **Rejected.** We'd carry everyone's postage costs and disputes: the opposite of the Stripe decision |

Either way GekkoSuite ends up with **one EasyPost API key per org**, so A and B share all the code below; only the
"connect" step differs. Build A, keep B as a hidden "I already have EasyPost" path.

Because the key is a real secret (it can spend the client's money on postage), unlike Stripe Connect's `acct_…` id,
it is **stored encrypted** and never sent to any browser (see "How it's built").


## What it costs

- **GekkoSuite: $0.** No partner fee for the referral API; we don't mark up labels (same "no platform fee" choice as
  Stripe; a markup is possible later through the partner program, but it's a business decision, not planned).
- **The client:** postage at EasyPost's discounted rates (USPS commercial pricing out of the box), plus EasyPost's
  own fee. Published terms: **free for the first 3,000 labels a month, then $0.08 a label** on the standard wallet
  plan; $20/month if they bring their own UPS/FedEx accounts. One source says the 3,000 cap was dropped in Nov 2026,
  and referral-customer pricing isn't published, so **confirm with EasyPost sales** when applying (step 0).
- The client's wallet tops up from their card automatically (defaults: recharge $100 when the balance hits $0;
  adjustable).


## What the client does (the handoff)

Staff app → **Settings → Shipping labels** (needs a new permission `shipping:settings`, Org Admin):

1. **Set up shipping labels.** GekkoSuite creates their EasyPost account (option A). One click; they accept
   EasyPost's terms in the same screen (creating a referral customer through the API certifies that).
2. **Add a payment method.** A button opens EasyPost's own hosted page (`POST /v2/customer_portal/account_link`), where
   they add a card or bank account. GekkoSuite never sees card numbers.
3. **Ship-from address.** Per store (a store's address is where packages leave from). Checked with EasyPost's
   address verification on save.
4. **Optional: their own carrier accounts.** If they have negotiated UPS/FedEx rates, they connect those accounts in
   the same EasyPost hosted page; otherwise EasyPost's built-in carrier accounts are used.
5. **Package presets** (e.g. "Small box 10×8×4", "Mailer"): so staff only type a weight when shipping.
6. **Disconnect** removes the key from GekkoSuite (their EasyPost account and balance stay theirs).

Then a client-facing PDF guide, like `handouts/Lumen-Labz-Stripe-Payments-Guide.pdf`, explains it in their words.


## What staff do: buy a label (Shipping → order page)

Next to **Add shipment** (manual, still there for local couriers and "OTHER"), a new **Buy label** button:

1. Ship-to is the dealer's **shipping address** (prerequisite below); from is the fulfilling store's address.
2. Pick a package preset, type the weight (or dimensions). Address problems are shown before rates.
3. **Rates** appear: carrier, service, price, delivery estimate (`POST /v2/shipments` returns them; cheapest
   first, with a per-org default carrier/service to preselect).
4. **Buy** (`POST /v2/shipments/{id}/buy`). The label is paid from the client's EasyPost wallet. GekkoSuite then
   creates the `shipment` row automatically (carrier, tracking number, ship date = today) and **emails the dealer**
   exactly as the manual flow does.
5. **Print**: 4×6 label as PDF (any printer) or ZPL (thermal printers like Zebra/Rollo), chosen in settings.
   Reprint any time while the label is valid.
6. **Void** an unused label (`POST /v2/shipments/{id}/refund`): the shipment is marked voided and the postage goes
   back to the client's wallet after the carrier confirms (USPS takes days). Photos work as today.

A split order (`docs/shipments.md`: several shipments per order) is just **Buy label** more than once.


## What the dealer gets

Everything they get today, plus **live status**: "Pre-transit / In transit / Out for delivery / Delivered", the
latest scan and estimated delivery on the order in the portal, and an optional "Delivered" email. EasyPost
**Trackers** are created with each label automatically; we receive updates by webhook.

Manually entered shipments can get the same status: create a Tracker (`POST /v2/trackers`) from the typed tracking
number. Not first priority.


## How it's built

| Piece | Detail |
|---|---|
| Library | EasyPost's official .NET client (`EasyPost-Official` on NuGet). One client per request, built with the org's key |
| `shipping_connection` (new, one per org) | EasyPost user id, **production key encrypted** (ASP.NET Data Protection with keys in Azure Key Vault, or a key-encryption key in config; never logged, never returned by any endpoint), `mode` (TEST/LIVE), webhook id, status, connected by/at. Standard tenant RLS (`1_0_20` pattern) |
| Store ship-from address | Address columns on `store` (or reuse existing ones if present) plus EasyPost's verified address id |
| `customer_shipping_address` (new) | **Prerequisite**: dealers have no shipping address today (invoices use billing for both). One or more per business customer, a default, editable by staff in Dealers and later by the dealer in the portal; the order captures a **snapshot** of the ship-to at checkout, so editing the address doesn't rewrite old orders |
| `package_preset` (new) | Name, length/width/height, default weight; per org |
| `shipment` (extend) | `source` (MANUAL/EASYPOST), EasyPost shipment id, service, postage amount, label format, `tracking_status`, `tracking_status_at`, `estimated_delivery`, `voided_at`. Label files are fetched from EasyPost's URL when printing (not stored), or cached like photos if their URLs expire |
| Endpoints (staff) | `POST /organization/shipping/connection` (connect), `GET …/connection/billing-link`, `DELETE …/connection`; `POST …/{orderId}/rates`, `POST …/{orderId}/labels` (buy, with the chosen rate id), `GET …/labels/{shipmentId}` (print), `POST …/labels/{shipmentId}/void`. Buy/void need `dealer_order:ship`; connection needs `shipping:settings` |
| Webhook | `POST /webhooks/easypost`. EasyPost webhooks are per account, so we register one for each client's account at connect time, with its own **secret**; each request's HMAC signature header is checked before anything is read; the event's user id maps to the org. Handles `tracker.updated` (status) and `refund.successful` (void confirmed). Idempotent (events can repeat or arrive out of order: keep the latest `updated_at`) |
| Double-buy guard | Buying is money: one in-flight purchase per order (row lock or idempotency key), and the "Buy" button disables while waiting. A timed-out buy is checked with EasyPost before retrying |
| Test mode | EasyPost test keys buy fake labels for free and have magic tracking numbers (e.g. `EZ1000000001` … `EZ7000000007`) that walk through every status. Local dev and the demo org use test mode |


## Built so far: connect by pasted API key (interim, decided 2026-12-17)

The user chose to start with **option B** (the client pastes their EasyPost key) and move to a Forge partner account
(option A) later. Forge only changes how the key is obtained; everything below keeps working.

| Piece | Detail |
|---|---|
| `organization_shipping_account` (`1_0_27`) | One row per org: `provider` (EASYPOST), `api_key_encrypted`, `api_key_last4`, `test_mode`, the EasyPost account id/name/email, who connected it and when. Standard tenant RLS |
| `SecretProtector` | AES-256-GCM; key = **`SECRETS_ENCRYPTION_KEY`** env var (or `Secrets:EncryptionKey`), 32 random bytes in base64. The org id is the associated data, so a key copied onto another org's row won't decrypt. **Losing or changing it means every client must paste their key again.** Missing = shipping labels "not set up on this server" |
| `EasyPostGateway` | Plain `HttpClient` (named client "EasyPost", `https://api.easypost.com/v2/`), key as basic-auth user. Checks a key with `GET /users` (falls back to `GET /addresses` if that endpoint isn't open to the key). EasyPost answers a bad key with 401, or **403 `APIKEY.INACTIVE`** (seen 2026-12-17); both show "EasyPost didn't accept this API key" |
| `ShippingLabelService` | Connect (format check `EZAK…`/`EZTK…`, ask EasyPost, encrypt, save), check again, disconnect (deletes the row), and `GetApiKeyAsync` for the next steps. Test key → `test_mode` |
| Endpoints | `GET /organization/shipping-labels`, `PUT …/easypost` `{ apiKey }`, `POST …/easypost/check`, `DELETE …/easypost`. All need **`organization:edit`** (same as the Stripe connection, so no new permission yet; the planned `shipping:settings` isn't needed) |
| Staff UI | **Shipping labels** in the org sidebar (`/organization/shipping-labels`): sign-up steps, password-type key field, then account name/email, masked key (`EZTK…a1b2`), test/production badge, Check key, Replace key, Disconnect |

Not done in this step: registering EasyPost's tracking webhook (needs a public URL; step 4), and the EasyPost-hosted
billing page (Forge only; with a pasted key the client manages billing at easypost.com).


## Built: dealer shipping addresses and the order's ship-to (`1_0_28`, 2026-12-17)

**Decided by the user 2026-12-17: the ship-to comes from the order** (chosen by the dealer at checkout), **dealers
manage their own addresses in the portal** (Addresses page, and "Add a new address" in the review step), staff can
manage the same list, and **staff can correct an order's ship-to** (a typed address changes only that order). Buy
label shows the order's ship-to prefilled, editable before getting prices.

| Piece | Detail |
|---|---|
| `customer_shipping_address` | Several per dealer: label ("Warehouse"), recipient (attention) and/or company, line1/line2, city, state, ZIP, country (default US), phone, `is_default` (one per dealer, partial unique index). Same-org BUSINESS-only trigger, tenant RLS. Hard-deleted: orders keep their own copy |
| `sales_order.ship_to_*` | A **copy** of the address on the order (recipient, company, lines, city, state, ZIP, country, phone): editing or deleting a saved address never changes an order already placed. All-or-none and dealer-orders-only CHECKs |
| Validation (`ShippingAddressService`) | Line1, city, state, ZIP required; recipient or company; US: two-letter state, 5-digit ZIP or ZIP+4; max 50 addresses a dealer. The first address becomes the default; making one default clears the other in one transaction; deleting the default promotes the oldest left |
| Checkout | `POST /dealer/orders` takes `shippingAddressId`; none given = the default; a dealer with **no** addresses can still order (no ship-to). Another dealer's address id is a 400 |
| Dealer self-service | `GET/POST /dealer/shipping-addresses`, `PUT/DELETE …/{addressId}`, scoped by the token's dealer (another dealer's address is a 404); same validation and default rules. Portal: **Addresses** page in the nav |
| Order ship-to correction | `PUT /organization/shipping/{orderId}/ship-to` takes `{ addressId }` (copy a saved address) **or** `{ address: {…} }` (typed; validated like a saved one; only the order changes). Staff UI: Ship to → **Edit address** / **Use a saved address**; Buy label → Ship to card with **Edit address** (saved to the order when prices are fetched) |
| Endpoints | Staff: `GET/POST /organization/business-customers/{id}/shipping-addresses`, `PUT/DELETE …/{addressId}` (read / `business_customer:edit`); `GET /organization/shipping/{orderId}/ship-to-options` and `PUT …/ship-to` `{ addressId }` (`dealer_order:ship`, so packers who can't open Dealers can still fix an order's ship-to). Dealer: `GET /dealer/shipping-addresses`. Order DTOs (staff and dealer) carry `shipTo` |
| Staff UI | Dealer page → **Shipping addresses** tab (cards, add/edit dialog, make default, delete). Shipping order page → **Ship to** section (address, or a picker from the dealer's addresses; Change) |
| Portal | Review step → **Ship to** radio list (default preselected; a note when there are none); order page shows the ship-to |

Ship-from is the fulfilling **store's** existing address (`store.address`, `city`, `state`, `postal_code`, `country`,
`phone`, from `1_0_0`); nothing new is stored for it. Not done: printing the ship-to on invoices and in the
"shipped" email.


## Built: ship or pickup (`1_0_30`, 2026-12-17)

The user's rule: **every dealer order is either shipped or picked up, and a shipped order must have an address.**

| Piece | Detail |
|---|---|
| `sales_order.fulfillment_method` | SHIP or PICKUP, dealer orders only; a PICKUP order never has a ship-to (CHECK). Existing dealer orders were backfilled to SHIP |
| Checkout | `POST /dealer/orders` takes `fulfillmentMethod` (default SHIP). SHIP needs an address (the chosen one, else the default); with none, a 400 "Add a shipping address … or choose pickup" before anything is written. PICKUP ignores addresses |
| Preview | `POST /dealer/orders/preview` returns `pickupStoreName` and `pickupAddress` (the home store) for the choice |
| Staff | `PUT /organization/shipping/{orderId}/fulfillment` `{ method }` switches it (PICKUP clears the ship-to); setting a ship-to makes it SHIP. Label prices refuse PICKUP orders |
| Portal | Review step: **Ship it to me / I'll pick it up** (pickup shows the store and its address); Ship shows the address choice and **Place order is disabled until an address is chosen or added**. Order page shows Pickup + store address, or Ship to |
| Staff UI | Shipping list: **Pickup** badge. Order: Ship / Pickup switch in the Ship to section; pickup orders hide Buy label and suggest recording the collection with Add tracking manually → Other |

Gap: a pickup order recorded with carrier Other still sends the "has shipped" email wording.

## Built: buy, print and void labels (`1_0_29`, 2026-12-17)

Tested end to end with a test key on 2026-12-17: 11 USPS/FedEx rates for a 2 lb 4 oz box, bought USPS Ground
Advantage ($8.72 test), PDF label served, second buy refused (409), manual delete refused, void → refund "submitted".

| Piece | Detail |
|---|---|
| `shipment` (+`1_0_29`) | `source` (MANUAL/EASYPOST), `easypost_shipment_id` (unique: one label, one shipment), `label_service`, `postage_amount`, `label_url`. Staff-only in DTOs; the dealer sees the carrier and tracking as before |
| Prices | `POST /organization/shipping/{orderId}/label-rates` `{ pounds, ounces, length?, width?, height? }` → EasyPost `POST /shipments` with from = the order's **store** address (+ org name, store phone), to = the order's **ship-to**, `reference` = order id, 4x6 PDF. Returns `easyPostShipmentId`, rates cheapest first (carrier/service tidied: `FEDEX_2_DAY` → "2 Day"), carrier messages, `testMode`. Nothing is charged |
| Buy | `POST …/{orderId}/labels` `{ easyPostShipmentId, rateId, note?, notifyDealer }`: re-reads the EasyPost shipment and checks its `reference` is this order; refuses if already recorded; if EasyPost already bought it (a timed-out earlier attempt) records it instead of buying again; then saves an EASYPOST shipment shipped today and emails the dealer like a manual one |
| Void | `POST …/shipments/{id}/void-label`: EasyPost refund; `rejected` keeps the shipment, otherwise it's deleted. A manual Delete of a label shipment is refused (the postage would be lost track of). Refund progress is visible in EasyPost, not GekkoSuite |
| Errors | Missing ship-to, store without a full address, no key, bad weight/size, EasyPost errors (an address it can't verify adds "check the ship-to and the store's address") are 400s with plain messages |
| Staff UI | Shipping order → Shipments: **Buy label** (weight lb+oz, optional box size → prices list → note, email dealer → "Buy label · $8.72"; the PDF opens to print), **Add tracking manually** beside it. Label cards show service and cost, **Print label**, and **Void label** instead of edit/delete |

Gaps: stores need a full address (Lumen Labz Warehouse has none yet); no package presets; no address
verification before rating; refund status isn't tracked after the void; no tracking webhooks yet (step 4).


## Build order

0. **Before code:** open a GekkoSuite EasyPost account; **ask sales to enable the referral-customer (partner) API**,
   and confirm what referral customers pay per label. Meanwhile develop with a test key (option B path).
1. ~~**Shipping addresses** for dealers + snapshot on the order~~ (done 2026-12-17, `1_0_28`); ship-from is the store's
   address. Check stores have a full address before buying labels (step 3).
2. ~~**Connect** screen~~ (pasted key: done 2026-12-17). Still to do: ship-from check and package presets; with
   Forge, "create my account" and the hosted billing link.
3. ~~**Buy label** on the order page~~ (done 2026-12-17, PDF only; ZPL and presets later).
4. **Tracking**: webhook, status on staff and portal order pages, optional "Delivered" email.
5. **Handoff**: client guide PDF in `handouts/`, `shipping:settings` in the real seed, a checklist for
   going live (production partner key in Key Vault, webhook URL reachable from the internet).


## Decisions for the user

- **EasyPost instead of the Pirate Ship spreadsheet plan** (`docs/shipments.md`, "Not done yet")? Recommended: yes.
  Both need shipping addresses first; EasyPost needs no export/import step and gives live tracking. Pirate Ship's
  rates are similar for USPS. Manual entry stays either way.
- ~~**Option A (sub-accounts) vs B (client pastes key)**~~: decided 2026-12-17, B now, Forge (A) later.
- **Markup on labels**: none, matching the Stripe "no platform fee" decision, unless you want one.
- ~~Dealer edits their own shipping addresses in the portal, or staff only at first?~~ Dealers manage their own, staff
  too (user, 2026-12-17).
