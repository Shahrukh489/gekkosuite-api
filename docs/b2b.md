# B2B: planning doc

**Goal:** an all-in-one system that manages every outlet of a vendor: physical stores, dealer/B2B
channels, and (later) other online channels, all as peers in one model.

Nothing here is built yet. Same spirit as `docs/customers.md` and `docs/dealer-portal.md`: a plan,
checked against what's actually migrated today, not assumed.


## 1. Is the dealer portal "another store"?

**Decision:** the dealer itself is not a store. The catalog it orders from should be: specifically a
`store` row with `type = 'ONLINE'`, which already exists in the schema.

### What a store is (`CLAUDE.md`)

| | Store | Dealer |
|---|---|---|
| Catalog | Owns its own `store_product` rows (own stock, own price) | None of its own; orders from a store's catalog |
| Access | Staff `membership` / `user_account` logins, scoped RBAC | `customer_contact` + `password_hash`; no membership, no RBAC (`docs/dealer-portal.md`, "Dealer authentication") |
| Created via | `store:create` (elevated, org-admin only) | Same flow as any customer: BUSINESS `customer` + first `customer_contact` |
| Surface | Store switcher, own dashboard, inventory checks, purchase orders, returns | Browses a catalog, places orders, nothing else |
| Boundary | Internal; only staff with a membership can act as it | External; a B2B customer acting from outside the org |

A dealer doesn't sell, it buys. That's a `customer` (`customer_type = 'BUSINESS'`) + `customer_contact`
relationship (`docs/customers.md`), not a store.

### Where the catalog lives: an ONLINE store

`store.type` is already `ONLINE | PHYSICAL` in the migrated schema (`docs/database.md`). Every
physical-location column is nullable specifically for an ONLINE row, and `docs/returns.md` already
treats `ONLINE` as a real outlet (its own later-phase return flow). That's the mechanism for a
dealer-specific catalog: staff create a `store` with `type = 'ONLINE'`, and a dealer's
`customer.home_store_id` points at it instead of a physical location.

This replaces `docs/dealer-portal.md`'s original assumption: `home_store_id` pointing at an ordinary
`PHYSICAL` store, reusing its live shelf stock/price as-is. That assumption had no way to give a dealer
different pricing, curation, or descriptions, since a `PHYSICAL` store's `store_product` rows *are* the
shelf. An ONLINE store fixes this with zero schema changes, reusing everything `docs/product.md` already
defines:

- **Its own `store_product` rows**: own `name`, `description`, `category`, `brand`, `price`,
  `tax_rate`, `is_active`. Staff decide exactly what's listed and how.
- **Variants** (`store_product_group`): unchanged, if a dealer item comes in sizes/flavors.
- **Sharing** (`product_id`): the same identity that lets the org recognize "the same item" across
  stores for reporting. Also load-bearing for stock visibility, see [Section 3](#3-stock-visibility-showing-what-other-stores-have).
- **Orders**: a dealer's `sales_order` rows land on whichever store actually fulfills each line,
  `channel = 'DEALER_PORTAL'`, `customer_id` / `placed_by_contact_id` set. Same mechanism
  `docs/dealer-portal.md` already designed; see Section 3 for how a dealer's order can touch more than
  one store.

### Where the ONLINE store's stock comes from

Resolved in [Section 3](#3-stock-visibility-showing-what-other-stores-have). Short version: no dedicated
source store. The dealer sees live stock at every store carrying the same item and picks which one
fulfills each line.

### Other open questions

- **One ONLINE store, or several?** Nothing forces exactly one. An org could run a B2B ONLINE outlet
  and a separate B2C web-storefront ONLINE outlet later, each with its own catalog. Schema already
  allows it; not deciding now.
- **Does a BUSINESS customer bypass the per-store sharing toggle?** Open question #1 from
  `docs/customers.md`, still unresolved. Doesn't block v1 (a dealer always has exactly one
  `home_store_id` regardless of the answer), but still an open decision.


## 2. How do products get onto the ONLINE store's catalog?

**Decision:** the sharing mechanism for this already exists (`product`, `docs/product.md`), but the flow
to use it doesn't. This is a missing action, not a missing schema.

### What exists today

With `organization.allow_share_products` on, creating a product does two inserts in one transaction: a
shared `product` row (org-wide identity, no price/stock/cost) and the `store_product` row (that store's
own copy, linked via `product_id`). Multiple `store_product` rows can point at the same `product_id`:
that's the structural definition of "the same item across stores."

### The gap

`docs/product.md`'s "Known gap":

> Creating with sharing on always inserts a new `product` row; it never looks up an existing shared
> product to link to instead. Two stores independently creating "Bic Lighter Blue" get two separate
> shared rows, not one.

Listing an existing physical-store item onto the ONLINE store needs exactly the missing path: link to
the item that already exists, not create a second, disconnected shared identity. Today,
`POST /stores/{storeId}/products` only creates from a request body; it has no "link this store's copy
to a product I already have in mind" mode.

### What needs to be built

A "list an existing product to another store" action:

1. Staff, viewing a `PHYSICAL` store's product, choose "list on ONLINE store" (or any target store).
2. **Sharing on, product already has a `product_id`:** create a new `store_product` on the target store,
   linked to that same shared row. No new `product` insert; this is the missing link path, and fixes
   the known gap as a side effect.
3. **Sharing off, or no `product_id` yet:** a one-time **copy** instead of a link: a new, independent
   `store_product` row on the ONLINE store, pre-filled from the source (`name`, `description`,
   `category`, `brand`, optionally `price`/`tax_rate` as a starting point). No ongoing relationship
   afterward; editing one row never touches the other.
4. Either way, `price` / `stock` / `tax_rate` on the new row are entered or confirmed at listing time,
   never silently inherited, matching "stock and price always stay per-store" (`CLAUDE.md`).

No new table, no schema change: the shared `product` identity and the per-store price/stock rule
already say the right thing. This is an endpoint plus a "link to existing" UI step (a product picker
scoped to "products at store X not yet listed at store Y").

### Open question

A dealer/ONLINE catalog is realistically dozens of items at once. Is listing a one-product action
repeated by staff, or a bulk picker (multi-select from a source store, list all to the ONLINE store in
one action)? Leaning bulk, not designed here.


## 3. Stock visibility: showing what other stores have

**Decision:** no dedicated "source store" link, no new column. The dealer sees a live per-store stock
breakdown for each item (every store that shares its `product_id`) and picks which store fulfills each
line. Price stays independent regardless, on the ONLINE listing's own row.

This replaces an earlier draft of this section, which had one ONLINE store live-linked to exactly one
chosen physical store's stock. Dropped in favor of this because it needs zero schema change and never
touches the checkout transaction's stock-decrement path, only its pricing.

### The model

- A dealer-facing listing is still the ONLINE store's own `store_product` row (Section 1), created
  through Section 2's **link** path so it carries a real `product_id`.
- To show stock, look up every `store_product` row across the org sharing that same `product_id`, each
  with its own live `stock`. An item only listed on the ONLINE store, with nothing else sharing its
  `product_id`, simply shows its own stock: "independent" isn't a separate setting, it falls out
  naturally from whether anything else links to the same product.
- The dealer sees this as a per-store breakdown and chooses which store to buy from, per line. A cart
  can span more than one store.
- **Price always comes from the ONLINE listing**, never from whichever store the dealer picks to fulfill
  the line. Two different physical stores could sell the same item at two different prices; the dealer
  still only ever sees the one dealer-facing price.

### What this means for checkout

Nothing changes about *where* stock gets decremented: still the store actually fulfilling the line, in
its own `store_product` row, exactly like today. `OrderService.CreateOrderAsync`
(`gekkosuite-api/src/GekkoSuite.Api/Services/OrderService.cs`) already operates one store at a time, so
a dealer's order simply calls it once per store the cart touches instead of once per cart: one dealer
checkout can produce several `sales_order` rows, one per store, each `channel = 'DEALER_PORTAL'` with
the same `customer_id` / `placed_by_contact_id`.

The one real change: `CreateOrderAsync` today always reprices every line from the *selling* store's own
`store_product.price` ("Price, tax, and totals are never taken from the client"). A dealer line needs to
be priced from the ONLINE listing instead, even though the stock/write lands on a different store. A
narrow, explicit exception, not a rewrite of the pricing rule for POS sales.

### Why Section 2's *link* path still matters here

Cross-store stock visibility only exists for a linked listing (`product_id` set): that's the join key
used to find every other store carrying "the same item." A **copied** listing (Section 2's fallback,
sharing off or no `product_id`) has nothing to join against, so it only ever shows the ONLINE store's own
stock. Same dependency as before, just serving lookup instead of live decrement now.

### Related, deferred: inter-store transfers

A real "move stock from store B to store A" transfer feature was raised as a future want. It's
orthogonal to this: a dealer buying directly from whichever store's stock they picked needs no stock to
physically move anywhere. Transfers would matter for restocking one store from another's surplus, a
separate replenishment feature, not required for this model and not designed here.

### Open questions

- Does the dealer see which store fulfills each line (store name/location visible), or just an
  anonymized "N available"? Dealers are external, worth an explicit call.
- Per-line store choice, or does the portal try to keep a whole order on one store when possible and
  only split when it has to? Not decided.

### Out of scope for now: a dealer's own external website

Earlier draft of this doc considered letting a dealer's own website integrate directly against the
dealer API. Dropped, not deferred with a workaround. No external-website integration is being built
right now, so there's no server-to-server auth mechanism to design here.

Direction instead: an auto-generated storefront website, built and hosted by us for an org's own
clients, reusing the same "product pool" concept as the ONLINE store above. That's a distinct feature
from the dealer portal (different audience: an org's own B2C clients, not a B2B dealer) and isn't
designed in this doc, noted here only so the ONLINE-store/product-pool work above is built in a way
that doesn't block it later.


## 4. Proposed: auto-route an order to the nearest store with stock

**Idea:** instead of (or as a default on top of) the dealer manually picking a store per line
(Section 3), use the dealer's own address to find the nearest store that actually has the item in
stock, and pre-fill that as the fulfilling store. Not decided or built, this section is the requirements
list for evaluating it.

### Builds on Section 3, doesn't replace its mechanism

The candidate set is already there: Section 3's per-store stock lookup (every `store_product` sharing
the item's `product_id`) already produces "which stores carry this and how much do they have." This
proposal adds one more step in front of it: rank that candidate set by distance to the dealer, instead
of (or before) showing it as a plain list. The order-line/checkout shape from Section 3 is unchanged
either way, the fulfilling store is still whichever store actually gets picked, price still always comes
from the ONLINE listing.

### What this actually requires

1. **Coordinates on both sides, which don't exist today.** `store` already has a real address
   (`address`, `city`, `state`, `postal_code`, `country` - `docs/database.md`) but no
   `latitude`/`longitude`. `docs/customers.md`'s `customer` table has the same shape of address fields,
   also with no coordinates, and it's explicitly a **billing** address, not necessarily a delivery
   address. A dealer's deliveries may need to go somewhere other than where their invoices are billed,
   so this may need its own address fields (on `customer` or `customer_contact`), not a reuse of the
   billing one.
2. **A geocoding step.** Coordinates don't come from a typed address for free, converting one to the
   other needs a geocoding provider (a third-party API call) run when a store's address or a dealer's
   delivery address is saved. This is a new external integration, nothing in the system does this today.
3. **A distance-ranking query.** Once both sides have coordinates, ranking candidate stores by distance
   needs either Postgres's `earthdistance`/`cube` extensions or full PostGIS, enabled at the database
   level, not something application code can do alone without them.
4. **A decision on how much this overrides dealer choice.** Section 3 deliberately gave the dealer the
   final pick of which store fulfills a line. Auto-routing could mean the nearest-with-stock store is
   just a **default the dealer still sees and can change** (keeps that decision intact), or a fully
   automatic assignment with no dealer-facing picker (reverses it). Needs an explicit call, not assumed
   either way.
5. **What happens when the nearest store doesn't have enough.** If the closest store has some stock but
   less than the requested quantity, does it fall through to the next-nearest store, split the line
   across two stores automatically, or hand it back to the dealer to sort out? Not decided, and each
   option is a different amount of checkout-logic work.
6. **A fallback for no or bad address data.** An incomplete or ungeocodable dealer address needs a sane
   default, most likely today's manual picker, or the existing `home_store_id`, rather than a hard
   failure.

### Open questions

- Is a dealer's delivery address a new field, or does it reuse `customer`'s billing address from
  `docs/customers.md`? Related to that doc's own compliance stance on minimizing collected address data.
- Real-time distance ranking on every catalog load, or a coarser periodic recompute? Live ranking is
  more accurate but adds a geocoding/spatial-query dependency to every catalog read.


## Summary

- A dealer is a `customer` (`customer_type = 'BUSINESS'`) plus `customer_contact` records, not a store.
  No membership, no RBAC, no store-switcher presence.
- The catalog a dealer orders from is a real `store` row with `type = 'ONLINE'`, using the existing
  `store.type` enum. `customer.home_store_id` points at it instead of a `PHYSICAL` store, which is what
  lets staff curate pricing, descriptions, and listings independently of any shelf.
- Getting products onto that ONLINE store reuses the existing `product` / `store_product.product_id`
  sharing mechanism, but needs a new "list an existing product to another store" action, since the
  current create flow only supports "insert a brand-new shared product," never "link to one that already
  exists." Fixing that also closes a pre-existing gap noted in `docs/product.md`.
- Stock is shown per store, not sourced from one designated store: for a linked listing, the dealer sees
  every store sharing its `product_id` and its live stock, and picks which store fulfills each line.
  Price always comes from the ONLINE listing, never the fulfilling store. No new column; this needs a
  lookup at read time and a narrow pricing exception in `OrderService.CreateOrderAsync` (price from the
  ONLINE row, write/decrement on whichever store the dealer picked), not a change to where stock lives.
- External-website integration for a dealer is out of scope for now (dropped, not deferred). The
  direction instead is a first-party auto-generated storefront for an org's own clients, reusing the
  same product-pool concept, as a distinct later feature.
- Auto-routing an order to the nearest store with stock is proposed, not decided. Unlike everything
  above, it's a real schema/infrastructure ask: coordinates on `store` and on a dealer's delivery
  address (neither exists today), a geocoding integration, and a spatial-query capability in Postgres.
  It ranks Section 3's existing candidate-store lookup by distance rather than replacing it.
- No schema change in Sections 1-3. Section 4 (auto-routing) is the one exception if it's ever built.

**Open questions carried forward:**

| # | Question | Blocks v1? |
|---|---|---|
| 1 | One ONLINE store per org, or several (e.g. B2B vs. B2C storefront)? | No |
| 2 | Does a BUSINESS customer bypass the per-store sharing toggle (`docs/customers.md` #1)? | No |
| 3 | Is listing a product to another store one-at-a-time or bulk? | No, needed before a real dealer catalog is usable |
| 4 | Does the dealer see which store fulfills a line (name/location), or just an availability count? | No |
| 5 | Per-line store choice, or does the portal try to keep an order on one store and only split when needed? | No |
| 6 | Auto-routing (Section 4): reuse `customer`'s billing address or a new delivery-address field? | No, not building this yet |
| 7 | Auto-routing (Section 4): live distance ranking per catalog load, or a coarser periodic recompute? | No, not building this yet |
