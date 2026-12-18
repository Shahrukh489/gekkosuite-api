# Inventory check plan

A plan for **stocktakes / physical inventory counts**: staff walk the floor, count what's actually on
the shelf, and the system reconciles that count against `store_product.stock` — recording *what was
counted, by whom, and what changed* instead of the silent "someone edited the number" that happens
today. This is the audited counterpart to `product.md`'s fourth stock-flow, "Manual correction — Staff
edits the product directly, set to whatever they enter."

Nothing here is built yet. There is no `inventory_check` table, no `InventoryController`, and no UI for
it — this doc plans it from scratch, the same way `returns.md` plans returns.


## Why this needs its own flow, not just editing `store_product.stock`

`product.md` documents four things that touch `stock`: purchases (+), sales (−), returns (+), and manual
correction (set directly). The first three are proper status-lifecycle flows — a `purchase_order` or
`sales_order` row records what happened, when, and the line-level detail, and the stock change happens
in the same transaction as the status flip. The fourth, manual correction, is just an `UPDATE
store_product SET stock = ...` with nothing behind it: no record of the old value, who changed it, or
why. `product.md` calls out negative stock as "the signal that a recount is overdue" — but today there's
no structured way to actually run that recount and leave a trail once it's done. This plan gives manual
correction the same shape the other three already have: a header + line items, a status lifecycle, and
the stock write happening at completion, not on every keystroke.


## What already exists to build on

| Piece | Where | Status |
|---|---|---|
| `store_product.stock` | `docs/product.md` | Live — INTEGER, can go negative, per-store |
| "Manual correction" stock-flow row | `docs/product.md`'s stock-flow table | Documented behavior, no audit trail — what this doc replaces |
| `product:edit` permission ("Edit products and stock") | seeded in `local/mock_data.sql`, granted to **Manager** only (not Cashier) | Exists, currently the only gate on stock edits — candidate gate for this feature too |
| Store-scoped stock model (stock never shared across stores) | `CLAUDE.md`, `docs/tenancy.md` | Means an inventory check is a **store** resource, same as `store_product` |
| Status-lifecycle + line-item pattern (`OPEN`/`COMPLETED`/`VOIDED`, stock change at completion) | `purchase_order`, `sales_order`, `sales_order_return` — `docs/product.md`, `docs/returns.md` | Established convention this doc follows |
| Text-search-only product lookup (no barcode/scanner assumed for v1) | `docs/returns.md` Phase 3 | Same precedent applies to picking products to count |

So the shape to copy already exists three times over in this codebase; this is the fourth application
of the same pattern, not a new one.


## Scope decisions I need from you before building

These are product calls, not implementation details — flagging them now so the schema doesn't have to
be redesigned mid-build. I've noted my lean on each so you can just flag disagreements.

1. **Full count vs. partial/cycle count.** Does starting a check snapshot *every* active product in the
   store (a full stocktake), or does staff add lines only for what they physically count, one product at
   a time (a partial/cycle count)? A full count is simple to reason about but heavy for a large catalog —
   every uncounted product needs an explicit "not counted" state, not silently treated as zero. **Lean:
   partial/cycle count for v1** — a check starts empty, staff add a line per product as they count it,
   and anything never added just keeps its current `stock` untouched. Full-catalog snapshot mode is a
   Phase 4 add-on (see below), not required to ship.
2. **Who can run a check, and is completion a separate approval step?** Today only `product:edit`
   (Manager, not Cashier) gates stock edits at all. **Lean: reuse `product:edit` as the single gate for
   the whole flow** — starting, adding lines, and completing a check all require it, no separate
   "Cashier counts, Manager approves" two-step. If you want Cashiers to be able to *count* (add lines)
   while only a Manager can *complete* the check, that's a second permission (`inventory_check:complete`
   or similar) gating just the completion endpoint — flag if you want that split.
3. **What happens to stock while a check is in progress?** A sale or purchase can land on a product
   *while* it's sitting on an open check's line, mid-count. Do we freeze that product's stock (block
   sales) until the check completes, or let the store keep operating normally? **Lean: never freeze —
   blocking a sale to protect a stocktake fights the "always be able to sell" POS priority.** Instead,
   `expected_qty` is only a snapshot for *displaying* the discrepancy to staff; completion computes the
   actual adjustment from `counted_qty` against whatever `stock` is *at the moment of completion*, not
   against the stale snapshot — so a sale that happens mid-count is never double-subtracted or silently
   undone. See the invariant in Phase 1.
4. **One open check per store, or several concurrent ones?** E.g. two staff each counting a different
   aisle/category at the same time. **Lean: allow multiple concurrent `OPEN` checks per store** — no
   store-wide lock. The one edge case this allows (the same product added to two different open checks by
   two different people) isn't schema-prevented; flag it in the UI as a warning if it comes up, rather
   than building locking machinery for it up front.
5. **Discrepancy notes: free text or fixed reason codes?** Returns went with a fixed dropdown for
   reportability (`docs/returns.md` Phase 3, step 3). **Lean: optional free-text `note` per line for v1**
   — a stocktake discrepancy is usually just "count was off," and a reason-code taxonomy (shrinkage,
   damage, supplier shortage, miscount) is only worth building once there's reporting that needs to roll
   it up, same reasoning `returns.md` used for its own reason field.
6. **Does completing a check touch `store_product.cost` or only `stock`?** A stocktake is normally
   quantity-only. **Lean: stock only** — cost corrections (e.g. discovering the wrong unit cost was
   entered) are a separate, existing manual product edit, not part of this flow.


## Phase 1: schema

```sql
-- Lifecycle of a check. OPEN = counting in progress, nothing applied to stock yet;
-- COMPLETED = counted quantities applied to store_product.stock; VOIDED = abandoned, never applied.
CREATE TYPE inventory_check_status AS ENUM ('OPEN', 'COMPLETED', 'VOIDED');

CREATE TABLE inventory_check (
    inventory_check_id    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    store_id              UUID NOT NULL REFERENCES store (store_id),
    organization_id       UUID NOT NULL REFERENCES organization (organization_id),  -- tenant stamp, for RLS
    status                inventory_check_status NOT NULL DEFAULT 'OPEN',
    name                  VARCHAR(256),   -- optional label, e.g. "Beverages aisle recount"
    started_by_user_id    UUID NOT NULL REFERENCES user_account (user_id),
    completed_by_user_id  UUID REFERENCES user_account (user_id),   -- NULL until COMPLETED
    created_at            TIMESTAMPTZ NOT NULL DEFAULT now(),
    completed_at          TIMESTAMPTZ                                -- stamped with status = COMPLETED
);
CREATE INDEX ON inventory_check (store_id);

CREATE TABLE inventory_check_product (
    inventory_check_id  UUID NOT NULL REFERENCES inventory_check (inventory_check_id),
    store_product_id    UUID NOT NULL REFERENCES store_product (store_product_id),
    expected_qty        INTEGER NOT NULL,   -- snapshot of store_product.stock when this line was added
    counted_qty         INTEGER NOT NULL,   -- what staff physically counted
    note                TEXT,
    counted_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    PRIMARY KEY (inventory_check_id, store_product_id)
);
```

**Invariants to guard** (app service is the primary guard; these are backstops, same convention as
`returns.md`'s Phase 1):

- Lines can only be added/edited while `inventory_check.status = 'OPEN'` — a `COMPLETED` or `VOIDED`
  check is a frozen record from then on, same as a `COMPLETED` order never gaining new lines.
- `expected_qty` is captured from `store_product.stock` at the moment the line is first added, purely as
  the discrepancy figure shown to staff (`counted_qty − expected_qty`) — it is **not** what gets applied
  to stock.
- Completing a check (per scope decision #3) sets, for every line, `store_product.stock =
  inventory_check_product.counted_qty` directly (an absolute set, not a delta), in the same transaction
  that flips `inventory_check.status` to `COMPLETED` and stamps `completed_by_user_id` /
  `completed_at`. This is the same "the write happens at the status flip, not before" rule `product.md`
  documents for the other three stock-flows.
- A `VOIDED` check never touches `store_product.stock`, same as a cancelled order/return.
- No uniqueness constraint stops the same `store_product_id` from appearing on two different `OPEN`
  checks at once (scope decision #4's concurrency lean) — whichever check completes second simply
  overwrites stock with its own `counted_qty`, on the ordinary last-write-wins basis of two sequential
  transactions. This is a deliberate simplicity trade-off, not an oversight.


## Phase 2: API

Following the existing repo pattern (`docs/api.md`'s style, `ProductRepository` as the template — see
also `returns.md` Phase 2):

| Endpoint | Scope | Permission | Notes |
|---|---|---|---|
| `POST /stores/{storeId}/inventory-checks` | STORE | `product:edit` | Starts a new `OPEN` check, optional `name`. |
| `GET /stores/{storeId}/inventory-checks` | STORE | `product:edit` | List checks (in-progress + history) for the Inventory tab. |
| `GET /stores/{storeId}/inventory-checks/{id}` | STORE | `product:edit` | One check + its lines, each showing `expected_qty` / `counted_qty` / discrepancy. |
| `PUT /stores/{storeId}/inventory-checks/{id}/products/{storeProductId}` | STORE | `product:edit` | Add or update a counted line. First call for a given product snapshots `expected_qty` from current `stock`; later calls on the same product just update `counted_qty`/`note`. Rejected once the check isn't `OPEN`. |
| `DELETE /stores/{storeId}/inventory-checks/{id}/products/{storeProductId}` | STORE | `product:edit` | Remove a mis-added line before completion. |
| `POST /stores/{storeId}/inventory-checks/{id}/complete` | STORE | `product:edit` | Applies every line's `counted_qty` to `store_product.stock`, flips status, stamps completer/time. |
| `POST /stores/{storeId}/inventory-checks/{id}/void` | STORE | `product:edit` | Cancels an `OPEN` check — no stock touched. |

If scope decision #2 lands on a split gate, `.../complete` moves behind a new `inventory_check:complete`
permission while the rest stay on `product:edit`; nothing else in the table changes.


## Phase 3: UI (Inventory tab / Products tab extension)

Gated by `product:edit` and a new store-scoped feature flag — add an **Inventory Checks** row to
`docs/overview.md`'s Store features table, alongside **Products**, since it's the same "manage the
store's own stock" family but a distinct enough workflow to be individually gateable per store/plan.

Flow:
1. **Start a check** — optional name (e.g. "Weekly beverages count"), creates an `OPEN` check.
2. **Add products as they're counted** — search-and-pick (same text-search pattern as the product picker
   and `returns.md` Phase 3's receipt lookup; no barcode scanning assumed for v1), enter the counted
   quantity. Each added line immediately shows the discrepancy (`counted − expected`) so staff can spot a
   miscount before moving on.
3. **Edit or remove a line** — re-count a product or undo a mis-added one, any time before completion.
4. **Complete** — a confirmation screen summarizing every line with a non-zero discrepancy (the ones that
   will actually change `stock`), then applies them all in one action.
5. **Void** — abandon the whole check; nothing it touched is applied.

The Inventory tab's **list/history** view mirrors `returns.md`'s Returns list: shows past checks
(who started/completed it, when, how many lines had discrepancies), filterable by date range — a
client-side filter over the fetched list at this size, same reasoning as returns.

Reuses existing patterns: `TableLayout` for the check list, the same product-search component the Sell
page and product picker already use, `usePermission`/`PermissionGuard` for the route gate.


## Phase 4: explicitly deferred

- **Full-catalog blind count mode** — starting a check snapshots every active `store_product` in the
  store with `counted_qty` unset, forcing staff to confirm or correct every single line (a true blind
  stocktake) rather than only touching what they choose to count. Only worth building once partial
  counts prove insufficient for a store's actual audit needs.
- **Barcode/scanner-driven counting** — same deferral `returns.md` makes for receipt lookup; add once
  scanning hardware is actually in scope.
- **Fixed discrepancy reason codes + shrinkage reporting roll-up** — layers on top of the free-text
  `note` column once there's a concrete reporting need (`docs/post-mvp.md`-style).
- **Two-step approval (count vs. complete as separate roles)** — the `inventory_check:complete` split
  from scope decision #2, only if a flat `product:edit` gate on both turns out to be too permissive.
- **Per-product lock during an open check** — preventing a sale from touching a product that's mid-count,
  instead of the recompute-at-completion approach in Phase 1. Only worth it if the mid-count-sale case
  turns out to cause real confusion in practice.
- **Cross-store reconciliation** — nothing here; a check only ever touches its own store's stock, matching
  the store-scoped stock model everywhere else in the schema.


## Summary: build order

1. Answer the 6 scope questions above (or confirm my leans).
2. Migrate `inventory_check` / `inventory_check_product` (Phase 1 schema), added to
   `tools/GekkoSuite.Database/Migrations/`.
3. `InventoryCheckRepository` + `InventoryCheckController` (Phase 2), following `ProductRepository`'s
   pattern.
4. Inventory tab in the UI (Phase 3), gated by `product:edit` + the new `inventory_checks` feature.
5. Everything in Phase 4 only after the above is live and being used.
