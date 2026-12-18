# Register plan: open/close, shift change, cash reconciliation

A plan for treating the cash register as a real, trackable thing: opened once a day with a counted
starting float, worked across one or more cashier shifts, and closed with a counted total that can be
compared against what the system expects. From notes taken in the 2026-09-01 meeting. Nothing here is
built yet, in the same spirit as `docs/returns.md` and `docs/customers.md`.


## Where things stand today (what this builds on, and what doesn't exist)

There is no register, shift, or cash-drawer concept anywhere in this system today, confirmed against
both the real migrations (`local/schema_combined.sql`) and every doc. What does exist:

| Piece | Where | Relevant because |
|---|---|---|
| `sales_order.sold_by_user_id` | migrated, real | Records who rang a sale, but nothing groups sales into a session or shift |
| `sales_order.payment_method` (`CASH` \| `CARD`) | migrated, real | The tender per sale already exists; a closing summary sums these |
| The Sell page's cash/card `RadioGroup`, `amountTendered`, computed `changeDue` | `gekkosuite-ui/src/pages/store/sell/sell.tsx` | The UI pattern a register-open float entry and a cash-count entry should both look and feel like |
| `membership` (`STORE`-scoped) | `docs/auth.md` | Who can act as a cashier at a given store, no new auth concept needed for "who can open a register" |

So this is a genuinely new subsystem: a new table (or two), new endpoints, and new UI, not an extension
of something half-built like `docs/returns.md` is.


## The two-level model: a register session, and shifts within it

The notes describe two different things that need to stay distinct:

1. **The register itself being open for the day** - started once, with a counted opening float, and
   closed once, with a counted final total. This is what "sell should be greyed out until the register
   is opened" refers to.
2. **A cashier's shift on that register** - a shift change hands the till to a different cashier
   without closing the register. The outgoing cashier still has to count their drawer at that moment
   (a closing summary), but the register itself stays open underneath the incoming cashier.

That's a parent/child shape, not one table:

```sql
CREATE TYPE register_session_status AS ENUM ('OPEN', 'CLOSED');

-- One open-to-close cycle for a store's register. v1 assumes one register per store - see Open
-- questions below if a store ever needs more than one physical till running at once.
CREATE TABLE register_session (
    register_session_id      UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    store_id                 UUID NOT NULL REFERENCES store (store_id),
    organization_id          UUID NOT NULL REFERENCES organization (organization_id),
    status                   register_session_status NOT NULL DEFAULT 'OPEN',
    -- the counted starting cash, and the itemized count that sums to it - see Denominations below
    opening_float            NUMERIC(12, 2) NOT NULL,
    opening_float_breakdown  JSONB NOT NULL,
    opened_by_user_id        UUID REFERENCES user_account (user_id),
    opened_at                TIMESTAMPTZ NOT NULL DEFAULT now(),
    -- set only when status moves to CLOSED
    closing_counted_cash     NUMERIC(12, 2),
    closing_counted_breakdown JSONB,
    closed_by_user_id        UUID REFERENCES user_account (user_id),
    closed_at                TIMESTAMPTZ
);
CREATE INDEX ON register_session (store_id);
-- a store can only have one OPEN session at a time - the sell-button gate and the open-register
-- action both read this
CREATE UNIQUE INDEX register_session_one_open_per_store ON register_session (store_id) WHERE status = 'OPEN';

-- One cashier's stretch of time on an open register. A shift change ends the current shift (with a
-- counted checkpoint) and starts a new one, without touching register_session.status.
CREATE TABLE register_shift (
    register_shift_id        UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    register_session_id      UUID NOT NULL REFERENCES register_session (register_session_id),
    user_id                  UUID NOT NULL REFERENCES user_account (user_id),
    started_at                TIMESTAMPTZ NOT NULL DEFAULT now(),
    ended_at                  TIMESTAMPTZ,
    -- the outgoing cashier's counted drawer at shift change, same shape as the session's own close
    counted_cash              NUMERIC(12, 2),
    counted_breakdown         JSONB
);
CREATE INDEX ON register_shift (register_session_id);
```

**Why a shift's closing summary doesn't close the register**: the notes are explicit about this - "will
take them to closing summary but not close the register." A `register_shift` closing is its own
checkpoint (`ended_at` + `counted_cash`), completely independent of `register_session.status`, which
only a real close-register action changes.

**How a sale gets attributed to a shift**: `sales_order` needs a way to know which shift (and
therefore which session) it belongs to, for the closing summary to sum "cash and credit receipts" per
shift/session. Two ways to get there:

- **A new `register_shift_id` FK on `sales_order`** (nullable while a store hasn't adopted this
  feature). Unambiguous, including for a sale made at the exact moment of a shift change. Requires the
  Sell checkout to know the active shift when it writes the order.
- **A time-range join** (`sales_order.created_at BETWEEN shift.started_at AND
  COALESCE(shift.ended_at, now())`, further scoped by `store_id`). No schema change to `sales_order`,
  but ambiguous for anything that lands exactly on a shift-change boundary, and every reconciliation
  query becomes a range join instead of a plain FK lookup.

Leaning toward the FK, correctness for money-reconciliation reports should not depend on a timestamp
race.


## Denominations: what the float/count breakdown actually holds

The notes ask for pennies, nickels, quarters, and bill denominations to be entered individually, not
just a lump sum. `opening_float_breakdown` / `closing_counted_breakdown` / `counted_breakdown` above are
all the same shape:

```json
{
  "penny": 40, "nickel": 20, "dime": 10, "quarter": 16,
  "bill_1": 50, "bill_5": 20, "bill_10": 10, "bill_20": 15, "bill_50": 2, "bill_100": 0
}
```

A `JSONB` column, not a fixed set of integer columns, staff enter counts per denomination, the total
(`opening_float`, `closing_counted_cash`, `counted_cash`) is computed client-side and re-verified
server-side as the sum of `count × face value` over a fixed, server-known denomination list, the same
"the app computes the money, the client only supplies inputs" principle `OrderService.CreateOrderAsync`
already applies to a sale's totals (`docs/product.md`). The $300-500/day figure from the notes is a
typical range to show as a UI hint/placeholder on the opening-float screen, not a validated business
rule, nothing here should reject a float outside that range.


## Gating the Sell button

`GET /stores/{storeId}/register-sessions/current` (or embedding an `openRegisterSession` field on the
existing store/dashboard read) tells the UI whether a store has an `OPEN` register_session right now.
The Sell nav item/button is disabled whenever it doesn't, matching the note directly: "sell button needs
to be grayed out if the register has not yet been opened." Clicking a disabled Sell (or landing on
`/stores/{storeId}/sell` directly with no open session) should route into the open-register flow
instead of just doing nothing.


## Cash out / closing summary

One screen, shown at two different moments with slightly different framing:

- **Shift change** (register stays `OPEN`): shows the outgoing cashier's activity since their
  `register_shift.started_at`, cash sales, card sales, refunds by method, expected cash
  (`register_session.opening_float` carried forward is misleading once more than one shift has run, so
  this is really "cash sales - cash refunds" for *this shift* plus whatever cash `float` was handed to
  this cashier at shift start, not the whole day's opening float - see Open questions), and the
  denomination-count input for what the outgoing cashier actually counts. Ends the shift
  (`register_shift.ended_at` + `counted_cash`/`counted_breakdown`), does not touch
  `register_session.status`.
- **Register close** (end of day): the same report shape, scoped to the whole `register_session` across
  every shift within it, plus the actual close action (`register_session.status = 'CLOSED'`,
  `closing_counted_cash`/`closing_counted_breakdown`, `closed_by_user_id`/`closed_at`).

Both need **every receipt, cash and card, listed on the record**, per the notes ("both cash and credit
receipts should be on this record"), a total alone isn't enough, staff need to see the composition
(same `TableLayout` receipt-list pattern `docs/ui.md`'s Receipts tab already uses, scoped by
shift/session instead of by date range).

**"Batch report = credit total."** Read as: the summary's card-sales total is what a cashier reconciles
against the physical card terminal's own end-of-day batch settlement, so it needs to be its own clearly
labeled line (not buried inside a combined "sales" figure), the number a manager expects to match the
terminal printout exactly.

**Variance**: `counted_cash - expected_cash` shown plainly on both the shift and session summaries,
expected cash for a session is `opening_float + cash sales - cash refunds` (refunds paid out in cash
reduce the drawer, same as any other cash leaving it); a `STORE_CREDIT` refund does not touch cash at
all (`docs/returns.md` Phase 1a) so it's excluded from this figure. Whether a variance blocks the close
outright or just gets flagged for a manager to review is an open question below.


## API sketch

Following the existing repo pattern (`BaseRepository`, tenant-stamped raw SQL, store-scoped permission):

| Endpoint | Permission | Notes |
|---|---|---|
| `GET /stores/{storeId}/register-sessions/current` | `register:read` (new) | The open session, if any, drives the Sell-button gate |
| `POST /stores/{storeId}/register-sessions` | `register:open` (new) | Opens one, float + breakdown, fails if one is already `OPEN` (the unique index backstops this) |
| `POST /stores/{storeId}/register-sessions/{id}/close` | `register:close` (new) | Counted total + breakdown, computes variance, flips to `CLOSED` |
| `POST /stores/{storeId}/register-sessions/{id}/shifts` | `register:open` or automatic on login | Starts a shift for the current user |
| `POST /stores/{storeId}/register-shifts/{id}/end` | own shift, or a manager override | The shift-change closing summary's submit action |
| `GET /stores/{storeId}/register-sessions/{id}/summary` | `register:read` | The closing-summary report, reused by both the shift-change and register-close screens |

Two new permissions (`register:open`, `register:close`) rather than reusing `order:refund` or an
existing one, opening/closing a drawer is a distinct action from selling or refunding and may want a
different role assignment (e.g. every cashier can open a shift, only a manager can close the day).


## Open questions

1. **One register per store, or could a store run several tills at once?** v1 above assumes one
   (`register_session_one_open_per_store`). A store with multiple physical registers would need
   `register_session` to carry its own identity/label per till, not just per store.
2. **Who can open a register - any cashier, or only a manager?** Not specified in the notes.
3. **What exactly counts as a shift's "expected cash" once it's not the first shift of the day?** Does
   the incoming cashier get handed a fresh sub-float out of the drawer, or do they just inherit
   whatever's physically in it from the outgoing shift? Changes what "expected" means on the shift-change
   summary.
4. **Does a variance block anything**, or is it purely informational for a manager to review after the
   fact? Not specified.
5. **`register_shift_id` FK on `sales_order`, or a time-range join?** Leaning FK, see above, not decided.


## Summary: build order

1. `register_session` + `register_shift` migration, plus the two new permissions.
2. `register:open`/`register:close`/shift endpoints, following the existing `StoreController` pattern.
3. Sell-button gate (`GET .../register-sessions/current`) and the open-register UI (denomination-count
   float entry).
4. Shift-change and register-close closing-summary screens, sharing one report component.
5. Answer the open questions above, particularly #1 and #2, before locking the permission model.
