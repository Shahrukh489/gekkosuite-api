# Split payment plan

A plan for letting one sale be paid with more than one tender, e.g. $30 cash and $20 card against a $50
total. From notes taken in the 2026-09-01 meeting. Nothing here is built yet.

**This one is different from `docs/register.md` and `docs/returns.md`: it touches a table that's
already real and in production use**, not a greenfield addition. `sales_order.payment_method` is a
migrated column, read and written by working code today. Treat this doc's schema section as a real
migration plan against live data, not a sketch.


## Where things stand today

| Piece | Where | Shape |
|---|---|---|
| `sales_order.payment_method` | migrated, real (`payment_method` enum: `CASH`, `CARD`) | One value per order, no way to express two tenders on one sale |
| `CreateOrderRequest.PaymentMethod` | `Dtos/CreateOrderRequest.cs` | A single string, `"CASH"` or `"CARD"` |
| `OrderService.CreateOrderAsync` / `OrderRepository.CreateOrderAsync` | `Services/OrderService.cs`, `Repositories/OrderRepository.cs` | Parses that one string into the `payment_method` enum, writes it once per order |
| Sell checkout's `RadioGroup` (`tenderType`), `amountTendered`, computed `changeDue` | `gekkosuite-ui/src/pages/store/sell/sell.tsx` | One tender selected for the whole sale; cash is the only one that can differ from the total (change) |
| `PaymentMethodBadge` | `gekkosuite-ui/src/pages/store/receipts/receipts.tsx` | Renders the single `order.paymentMethod` as one cash/card icon + label |

Every one of these assumes exactly one tender per sale. Split payment needs a real schema change, then
a coordinated update to each of the above, not just a UI addition on top.


## Schema: a payment line table

Same shape this codebase already uses for anything that can be more-than-one-per-order
(`sales_order_product`, `sales_order_return_product`):

```sql
-- Widen the existing enum rather than replacing it, SPLIT marks an order whose real breakdown lives in
-- sales_order_payment below, CASH/CARD keep meaning exactly what they mean today for a single-tender sale.
ALTER TYPE payment_method ADD VALUE 'SPLIT';

-- One row per tender applied to an order. Every order gets at least one row here, even a plain
-- single-tender sale, sales_order.payment_method becomes a fast-path summary, this table is the one
-- place that's always authoritative.
CREATE TABLE sales_order_payment (
    sales_order_payment_id  UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    order_id                 UUID NOT NULL REFERENCES sales_order (order_id),
    payment_method           payment_method NOT NULL,   -- CASH or CARD only here, never SPLIT
    amount                   NUMERIC(12, 2) NOT NULL,
    -- cash-only: what was physically handed over, for change-due; NULL for card
    tendered                 NUMERIC(12, 2)
);
CREATE INDEX ON sales_order_payment (order_id);
```

**Why widen the sale's own summary enum instead of just dropping `payment_method`**: every existing
read (the receipts list, the closing-summary work in `docs/register.md`, any future report) wants a
fast "what kind of sale was this" answer without joining a child table for the common single-tender
case. `SPLIT` is that fast answer for the new case, the detail always lives in `sales_order_payment`
regardless of whether it's one row or several, so there is exactly one place a line's actual
method/amount is authoritative, no drift between a summary column and a detail table disagreeing.

**Backfill**: every existing `sales_order` row gets exactly one `sales_order_payment` row inserted,
`payment_method` copied from the sale, `amount = total`, `tendered` copied over if that ever gets added
(it doesn't exist as a stored column today, cash change-due is currently computed client-side and
thrown away, see Open questions). One-time `INSERT ... SELECT` migration, not a trigger, existing rows
don't change again after it runs.


## What this touches in already-working code

Not additive, this is a coordinated change across both repos:

- `CreateOrderRequest`: `PaymentMethod: string` becomes `Payments: List<CreateOrderPaymentRequest>`
  (`{ method, amount, tendered? }`), at least one entry, amounts must sum to the order total (server
  validated, same "never trust the client's total" rule `OrderService.CreateOrderAsync` already applies
  to line pricing).
- `OrderService.CreateOrderAsync` / `OrderRepository.CreateOrderAsync`: write one `sales_order_payment`
  row per entry, set `sales_order.payment_method` to the single method if there's exactly one payment,
  `'SPLIT'` otherwise.
- `OrderDto` / `OrderEntity`: carry the payment breakdown (`payments: PaymentLineDto[]`) alongside the
  existing summary field, needed for the receipt detail and the register closing summary alike.
- `sell.tsx`'s checkout dialog: the `RadioGroup` gets a third option, **Split**, which reveals one
  amount field per tender instead of one field for the whole sale. Cash still allows a tendered amount
  greater than its own share (change on the cash portion only); card amounts must be exact, same rule
  as today, just scoped per line instead of to the whole sale.
- `receipts.tsx`'s `PaymentMethodBadge`: single-badge rendering only works when there's one payment row,
  a split sale needs to show each method + amount instead of one icon.


## Interaction with `docs/register.md`'s closing summary

A split-tender sale contributes to **both** the cash total and the card total on the register closing
summary, proportionally, a $30 cash + $20 card sale is $30 toward cash sales and $20 toward card sales,
not one $50 line sitting under a single bucket. This is exactly why `sales_order_payment` needs to exist
as real rows (not just a derived split at report time from a lump sum) - the closing summary sums this
table by `payment_method`, the same query shape whether a given order was single- or multi-tender.


## Interaction with `docs/returns.md`'s refund method

`sales_order_return.refund_method` is a single value today (`CASH`, `CARD`, `STORE_CREDIT`), same
one-tender assumption `sales_order.payment_method` had before this doc. A return against a split-tender
sale raises the same question in miniature: must the refund be split back across the original methods
proportionally (refund $30 to cash, $20 to card, matching how it was paid), or can staff pick one method
for the whole refund regardless of how the sale was originally tendered? This depends on
`docs/returns.md`'s still-open scope decision #2 (must a refund match original tender), flagging here
since split payment makes that question sharper, not something to resolve in this doc alone.


## Open questions

1. **How many tenders can one split sale have?** Two (cash + card) covers the example in the notes;
   nothing above hard-limits it to two, but the UI and validation need an actual answer, not an implicit
   one.
2. **What happens when entered amounts don't sum to the total?** Block confirming until they do (like
   today's `canConfirmSale` check), or auto-fill the remainder into the last-touched field?
3. **Does `STORE_CREDIT` become a valid tender at checkout**, not just a refund method? `docs/returns.md`
   Phase 4 already flags "redeeming store credit at checkout" as deferred, split payment is the natural
   moment that would unblock it (a store-credit line alongside cash/card), but it's not assumed in scope
   here unless asked for.
4. **Is `tendered` (cash handed over, for change) worth storing at all**, today it's computed client-side
   in `sell.tsx` and thrown away after the sale completes. Split payment is a natural point to start
   persisting it per cash line, if a printed receipt or an audit trail ever needs "customer handed over
   $50, got $5 back" after the fact.


## Summary: build order

1. `ALTER TYPE payment_method ADD VALUE 'SPLIT'` + `sales_order_payment` migration, plus the backfill
   for existing orders.
2. `CreateOrderRequest`/`OrderService`/`OrderRepository` updated to write payment lines, `OrderDto`
   updated to return them.
3. `sell.tsx`'s Split tender option and per-line amount entry.
4. `receipts.tsx`'s payment breakdown rendering for a `SPLIT` order.
5. Wire into `docs/register.md`'s closing summary once that's being built, the per-method sums need
   `sales_order_payment`, not the summary column, to be correct for split sales.
