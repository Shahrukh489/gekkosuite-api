-- 1_0_23: pay-first dealer orders (docs/online-payments.md, "Who pays when").
--
-- A dealer on net terms (NET_15/30/60) orders on account and pays the invoice later. Every other dealer
-- (DUE_ON_RECEIPT, or no terms) pays by card when ordering: the order is held, its stock set aside, while the
-- dealer is on Stripe's page. Paid → the order completes and an invoice is made, already paid. Not paid (the
-- page expires after ~30 minutes, or the dealer cancels) → the order is cancelled and the stock goes back.
-- Nothing is owed while an order waits, so it has no invoice until it's paid.

-- NULL for every order that wasn't pay-first (POS sales, on-account dealer orders).
ALTER TABLE sales_order ADD COLUMN prepayment_status TEXT;
ALTER TABLE sales_order ADD CONSTRAINT sales_order_prepayment_status CHECK (prepayment_status IN ('AWAITING', 'PAID', 'CANCELLED'));
-- Only a dealer-portal order can be pay-first (the register never charges through Stripe).
ALTER TABLE sales_order ADD CONSTRAINT sales_order_prepayment_dealer_only CHECK (prepayment_status IS NULL OR channel = 'DEALER_PORTAL');

-- A checkout either pays existing invoices (net-terms dealers) or one held order (pay-first dealers).
ALTER TABLE online_payment ADD COLUMN order_id UUID REFERENCES sales_order (order_id);
-- Stripe's page, kept so a dealer who closed the tab can go back to it while it's still open.
ALTER TABLE online_payment ADD COLUMN checkout_url TEXT;
ALTER TABLE online_payment DROP CONSTRAINT online_payment_has_invoices;
ALTER TABLE online_payment ADD CONSTRAINT online_payment_pays_something CHECK (cardinality(invoice_ids) > 0 OR order_id IS NOT NULL);
CREATE UNIQUE INDEX online_payment_one_per_order ON online_payment (order_id) WHERE order_id IS NOT NULL;
