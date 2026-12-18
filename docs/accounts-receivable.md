# Accounts receivable: dealer invoices, payments and balances

Dealers on terms (Net 15/30/60) don't pay at checkout: their orders are billed on account and paid later.
This is the ledger that tracks it. Step 1 of the plan (below) was built 2026-12-13: invoices, payments
recorded by staff, balances and aging, shown to staff and to the dealer. Money is never moved here — rows
record what was billed and what was received.

| Piece | Where |
|---|---|
| Tables `ar_invoice`, `ar_payment`, `ar_payment_allocation`, triggers, backfill of existing orders | `1_0_18.sql` |
| Permission `business_customer:record_payment` (`30000000-…-039`, Org Admin) | `local/mock_data.sql` |
| Staff: `GET /organization/business-customers/{id}/account`, `POST …/account/payments`, `POST …/account/payments/{paymentId}/void` | `AccountsReceivableController` |
| Dealer: `GET /dealer/account` | `DealerController` |
| Figures (balance, status, aging) | `AccountsReceivableService` |
| FIFO application of payments | `AccountsReceivableRepository.ApplyCreditOnConnectionAsync` |
| Invoice created with the order, same transaction | `OrderRepository.CreateOrderAsync` (`CreateOrderDto.InvoiceDate`), `DealerService` |
| Staff UI: dealer → **Account** tab | `gekkosuite-ui/src/pages/organization/dealer/dealer-account.tsx` |
| Portal: **Account** page | `gekkosuite-dealer-portal/src/pages/account.tsx` |


## The model

- **Invoice** = a dealer order billed on account (`payment_method = ACCOUNT`), 1:1. Dated in
  `Invoices:TimeZone`; **due date = invoice date + the dealer's terms** (`NET_30` → +30 days; due on
  receipt or no terms → same day). Its total never changes after issue.
- **Payment** = money received (check, ACH, wire, cash, card, other), entered by staff with the date it was
  received and a reference (check number, ACH trace, last 4 of a card). A full card number is refused
  (Luhn check on reference and notes). A mistaken or bounced payment is **voided with a reason**, never
  deleted.
- **Allocation** = how much of a payment paid which invoice. Always automatic, **first in, first out**: the
  oldest payment with money left pays the invoice that's due soonest. It runs after a payment is recorded,
  after one is voided (the invoices it paid reopen and other credit can cover them) and after a new invoice
  (existing credit pays it straight away).
- **Nothing derived is stored.** Paid per invoice, balance, credit and aging are worked out from the rows on
  every read, so a void can't leave a stale total behind.

| Figure | Meaning |
|---|---|
| Invoice status | `OPEN`, `PARTIAL`, `OVERDUE` (past due with a balance), `PAID`, `VOID` (order voided) |
| Balance | Open invoice amounts − unapplied credit. Negative = the dealer is in credit |
| Overdue | Open amounts past their due date |
| Aging | Open amounts: not yet due, 1–30, 31–60, 61–90, 90+ days late |

The invoice PDF (`docs/invoices.md`) now prints the due date, the real paid amount and balance, and
"Account Balance As Of …" like the paper invoice.


## Safety

- Every query is scoped to the org **and** the dealer; another org's dealer is a 404, and the dealer's own
  view comes only from its token (`docs/dealer-portal.md`, IDOR review).
- Database triggers back up the service: invoices and payments belong to a business customer of the same
  org, an allocation links a payment and invoice of the same dealer, and neither side can be over-applied.
- Changes to one dealer's account take a per-dealer lock, so two staff recording payments at once can't both
  apply the same open balance.
- The dealer's copy leaves out staff notes and who recorded each payment.


## Credit limit: staff approval (step 2, built 2026-12-13)

A dealer with a credit limit whose **balance + orders already awaiting approval + the new order** would exceed
it can still order, but the order waits for staff (`1_0_19.sql`, `DealerApprovalController`,
`DealerApprovalService`). The user chose approval over blocking.

| State | `sales_order` | Stock | Invoice | Dealer sees |
|---|---|---|---|---|
| Awaiting approval | `status` OPEN, `approval_status` PENDING, `approval_reason` | Held (taken) | None, no PDF | "Awaiting approval" banner |
| Approved | COMPLETED, APPROVED | Stays taken | Created, **dated the approval day**, emailed | Normal order |
| Declined | VOIDED, REJECTED, `approval_note` = reason | Put back | None, ever | "Declined: reason", emailed |

- Staff: **Approvals** page (sidebar, every waiting order in the org) and the same list on a dealer's Account
  tab. Approve takes an optional internal note; decline requires a reason, which the dealer is emailed.
  Permission `business_customer:approve_order` (`30000000-…-040`, Org Admin); listing needs `business_customer:read`.
- Orders with no credit limit, or within it, go straight through as before. Waiting orders count in no sales
  figures (dashboards and registers read COMPLETED only) but do count against the limit.
- A decision is made once: approving or declining an order that's no longer pending is a 404.

## Plan (what's next)

1. ~~Invoices, payments, balances, recorded by hand~~ — done 2026-12-13.
2. ~~**Credit limit at checkout**~~ — done 2026-12-13 (below): over the limit goes to staff for approval (the
   user's choice). Still open: an **overdue hold** (block or route to approval when an invoice is X days late).
3. **Statements, aging report, reminders** — monthly statement PDF, an org-wide receivables screen, emails
   before and after the due date.
4. **Online payment** — "Pay now" on invoices, card on file, optional autopay, via Stripe Connect (card
   numbers only ever in Stripe's own fields; GekkoSuite stays at PCI SAQ A).

Also open: staff choosing which invoice a payment pays (today it's always oldest first), returns as credit
notes and late fees. (Staff viewing/downloading a dealer invoice PDF: done 2026-12-14, `docs/invoices.md`.)
