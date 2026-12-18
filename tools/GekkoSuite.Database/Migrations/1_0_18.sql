-- ============================================================================
-- V1.0.18 — dealer accounts: invoices, payments, balances (docs/accounts-receivable.md).
--
-- A dealer order billed on account (payment_method ACCOUNT) is an invoice the
-- dealer pays later, by the due date its billing terms give (NET_30 = invoice
-- date + 30 days). Staff record the payments that come in (check, ACH, cash,
-- card...) and each is applied to invoices, oldest first. Money never moves in
-- here: these rows record what was billed and what was received.
--
--   ar_invoice             one per account-billed dealer order (1:1)
--   ar_payment             money received from a dealer; voided, never deleted
--   ar_payment_allocation  how much of a payment went to which invoice
--
-- Nothing derived is stored: an invoice's paid amount is the sum of its
-- allocations from live payments; a dealer's balance is its live invoices'
-- totals minus its live payments; a payment's unapplied credit is its amount
-- minus its allocations to live invoices. So a voided payment or order can't
-- leave a stale total behind.
-- ============================================================================

CREATE TABLE ar_invoice (
    invoice_id      UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    organization_id UUID NOT NULL REFERENCES organization (organization_id),
    -- the dealer business billed
    customer_id     UUID NOT NULL REFERENCES customer (customer_id),
    order_id        UUID NOT NULL UNIQUE REFERENCES sales_order (order_id),
    -- the order number, as printed on the invoice
    invoice_number  TEXT NOT NULL,
    -- the invoice date and when payment is due, as calendar dates (Invoices:TimeZone)
    invoice_date    DATE NOT NULL,
    due_date        DATE NOT NULL,
    -- copied from the order: an invoice never changes amount after it's issued
    total           NUMERIC(12,2) NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT ar_invoice_total_not_negative CHECK (total >= 0),
    CONSTRAINT ar_invoice_due_after_issue CHECK (due_date >= invoice_date)
);

CREATE INDEX ar_invoice_by_customer ON ar_invoice (organization_id, customer_id, due_date);

CREATE TABLE ar_payment (
    payment_id          UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    organization_id     UUID NOT NULL REFERENCES organization (organization_id),
    customer_id         UUID NOT NULL REFERENCES customer (customer_id),
    -- how it was paid
    method              TEXT NOT NULL,
    amount              NUMERIC(12,2) NOT NULL,
    -- the day the money was received (not when it was typed in)
    received_on         DATE NOT NULL,
    -- check number, ACH trace, last 4 of a card: never a full card number
    reference           TEXT,
    notes               TEXT,
    recorded_by_user_id UUID REFERENCES user_account (user_id),
    created_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    -- a mistaken payment is voided (kept for the audit trail), never deleted
    voided_at           TIMESTAMPTZ,
    voided_by_user_id   UUID REFERENCES user_account (user_id),
    void_reason         TEXT,
    CONSTRAINT ar_payment_method CHECK (method IN ('CHECK', 'ACH', 'WIRE', 'CASH', 'CARD', 'OTHER')),
    CONSTRAINT ar_payment_amount_positive CHECK (amount > 0),
    CONSTRAINT ar_payment_void_complete CHECK ((voided_at IS NULL) = (voided_by_user_id IS NULL))
);

CREATE INDEX ar_payment_by_customer ON ar_payment (organization_id, customer_id, received_on);

CREATE TABLE ar_payment_allocation (
    payment_id UUID NOT NULL REFERENCES ar_payment (payment_id),
    invoice_id UUID NOT NULL REFERENCES ar_invoice (invoice_id),
    amount     NUMERIC(12,2) NOT NULL,
    PRIMARY KEY (payment_id, invoice_id),
    CONSTRAINT ar_payment_allocation_amount_positive CHECK (amount > 0)
);

CREATE INDEX ar_payment_allocation_by_invoice ON ar_payment_allocation (invoice_id);

-- Backstops for the service's own checks (CLAUDE.md, defense in depth): an invoice and a payment belong to
-- one dealer of one org, an allocation only links a payment and an invoice of the same dealer, and neither
-- side can be over-applied. The row locks make two concurrent allocations queue rather than both pass.
CREATE FUNCTION ar_invoice_check_customer() RETURNS trigger AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM customer WHERE customer_id = NEW.customer_id AND organization_id = NEW.organization_id AND customer_type = 'BUSINESS') THEN
        RAISE EXCEPTION 'ar_invoice: customer is not a business customer of this organization';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM sales_order WHERE order_id = NEW.order_id AND organization_id = NEW.organization_id AND customer_id = NEW.customer_id) THEN
        RAISE EXCEPTION 'ar_invoice: order does not belong to this customer and organization';
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER ar_invoice_check_customer
    BEFORE INSERT OR UPDATE ON ar_invoice
    FOR EACH ROW EXECUTE FUNCTION ar_invoice_check_customer();

CREATE FUNCTION ar_payment_check_customer() RETURNS trigger AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM customer WHERE customer_id = NEW.customer_id AND organization_id = NEW.organization_id AND customer_type = 'BUSINESS') THEN
        RAISE EXCEPTION 'ar_payment: customer is not a business customer of this organization';
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER ar_payment_check_customer
    BEFORE INSERT OR UPDATE OF customer_id, organization_id ON ar_payment
    FOR EACH ROW EXECUTE FUNCTION ar_payment_check_customer();

CREATE FUNCTION ar_payment_allocation_check() RETURNS trigger AS $$
DECLARE
    payment_row ar_payment%ROWTYPE;
    invoice_row ar_invoice%ROWTYPE;
BEGIN
    SELECT * INTO payment_row FROM ar_payment WHERE payment_id = NEW.payment_id FOR UPDATE;
    SELECT * INTO invoice_row FROM ar_invoice WHERE invoice_id = NEW.invoice_id FOR UPDATE;

    IF payment_row.customer_id IS DISTINCT FROM invoice_row.customer_id
       OR payment_row.organization_id IS DISTINCT FROM invoice_row.organization_id THEN
        RAISE EXCEPTION 'ar_payment_allocation: payment and invoice belong to different customers';
    END IF;

    IF payment_row.voided_at IS NOT NULL THEN
        RAISE EXCEPTION 'ar_payment_allocation: payment is voided';
    END IF;

    IF (SELECT COALESCE(SUM(a.amount), 0) FROM ar_payment_allocation a
        WHERE a.payment_id = NEW.payment_id AND a.invoice_id <> NEW.invoice_id) + NEW.amount > payment_row.amount THEN
        RAISE EXCEPTION 'ar_payment_allocation: more allocated than the payment amount';
    END IF;

    IF (SELECT COALESCE(SUM(a.amount), 0) FROM ar_payment_allocation a
        JOIN ar_payment p ON p.payment_id = a.payment_id AND p.voided_at IS NULL
        WHERE a.invoice_id = NEW.invoice_id AND a.payment_id <> NEW.payment_id) + NEW.amount > invoice_row.total THEN
        RAISE EXCEPTION 'ar_payment_allocation: more allocated than the invoice total';
    END IF;

    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER ar_payment_allocation_check
    BEFORE INSERT OR UPDATE ON ar_payment_allocation
    FOR EACH ROW EXECUTE FUNCTION ar_payment_allocation_check();

-- Every dealer order billed on account so far becomes an invoice, dated in America/Chicago: the shipped
-- Invoices:TimeZone (appsettings.json), which new invoices use. Change both together if that setting changes.
INSERT INTO ar_invoice (organization_id, customer_id, order_id, invoice_number, invoice_date, due_date, total, created_at)
SELECT
    o.organization_id,
    o.customer_id,
    o.order_id,
    o.order_number,
    (o.created_at AT TIME ZONE 'America/Chicago')::date,
    (o.created_at AT TIME ZONE 'America/Chicago')::date + CASE cbd.billing_terms WHEN 'NET_15' THEN 15 WHEN 'NET_30' THEN 30 WHEN 'NET_60' THEN 60 ELSE 0 END,
    o.total,
    o.created_at
FROM sales_order o
LEFT JOIN customer_business_detail cbd ON cbd.customer_id = o.customer_id
WHERE o.channel = 'DEALER_PORTAL'
  AND o.payment_method = 'ACCOUNT'
  AND o.customer_id IS NOT NULL;
