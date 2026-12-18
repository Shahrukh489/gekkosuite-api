-- 1_0_22: online payments through Stripe Connect (docs/online-payments.md, accounts-receivable step 4).
--
-- Each organization connects its OWN Stripe account (Standard account, direct charges): a dealer's card or
-- bank payment is made on the org's account and paid out to the org. GekkoSuite stores only the account id
-- (acct_...), never a secret key, and takes no platform fee.
--
--   organization_payment_account  one Stripe connection per org, plus which methods dealers may use
--   online_payment                one dealer checkout (Stripe Checkout Session) and how it ended
--   stripe_event                  webhook events already handled, so a redelivery does nothing twice
--
-- A successful online payment becomes an ordinary ar_payment (recorded by no user), linked by its Stripe
-- PaymentIntent id; a refund in Stripe voids it (and records what's left), so a void may now come from the
-- system rather than a user.

CREATE TABLE organization_payment_account (
    organization_id      UUID PRIMARY KEY REFERENCES organization (organization_id) DEFAULT app_current_org(),
    -- the connected Stripe account, acct_...
    stripe_account_id    TEXT NOT NULL,
    -- the business name Stripe has for it, shown to staff so they can tell which account is connected
    business_name        TEXT,
    -- live (true) or test mode, from the platform key used when it was connected
    livemode             BOOLEAN NOT NULL,
    -- copied from Stripe's account object (account.updated keeps them current)
    charges_enabled      BOOLEAN NOT NULL DEFAULT FALSE,
    payouts_enabled      BOOLEAN NOT NULL DEFAULT FALSE,
    details_submitted    BOOLEAN NOT NULL DEFAULT FALSE,
    -- what dealers may pay with at checkout
    allow_card           BOOLEAN NOT NULL DEFAULT TRUE,
    allow_ach            BOOLEAN NOT NULL DEFAULT TRUE,
    connected_at         TIMESTAMPTZ NOT NULL DEFAULT now(),
    connected_by_user_id UUID REFERENCES user_account (user_id),
    updated_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT organization_payment_account_stripe_id CHECK (stripe_account_id ~ '^acct_[A-Za-z0-9]+$'),
    CONSTRAINT organization_payment_account_one_method CHECK (allow_card OR allow_ach)
);

-- Webhooks find the org by the account id, so one Stripe account serves one org.
CREATE UNIQUE INDEX organization_payment_account_stripe_account ON organization_payment_account (stripe_account_id);

CREATE TABLE online_payment (
    online_payment_id    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    organization_id      UUID NOT NULL REFERENCES organization (organization_id) DEFAULT app_current_org(),
    customer_id          UUID NOT NULL REFERENCES customer (customer_id),
    placed_by_contact_id UUID NOT NULL REFERENCES customer_contact (customer_contact_id),
    -- the account it was charged on (kept even if the org later connects another one)
    stripe_account_id    TEXT NOT NULL,
    checkout_session_id  TEXT UNIQUE,
    payment_intent_id    TEXT,
    amount               NUMERIC(12,2) NOT NULL,
    -- the invoices the dealer chose to pay; the payment is applied to these first
    invoice_ids          UUID[] NOT NULL,
    -- CREATED: checkout opened. PROCESSING: bank payment on its way. SUCCEEDED: money received (an ar_payment
    -- exists). FAILED: bank payment failed. EXPIRED: checkout abandoned.
    status               TEXT NOT NULL DEFAULT 'CREATED',
    -- CARD or ACH, once known
    method               TEXT,
    ar_payment_id        UUID REFERENCES ar_payment (payment_id),
    refunded_amount      NUMERIC(12,2) NOT NULL DEFAULT 0,
    -- a chargeback is open (or was lost) on it
    dispute_status       TEXT,
    failure_reason       TEXT,
    created_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT online_payment_status CHECK (status IN ('CREATED', 'PROCESSING', 'SUCCEEDED', 'FAILED', 'EXPIRED')),
    CONSTRAINT online_payment_method CHECK (method IS NULL OR method IN ('CARD', 'ACH')),
    CONSTRAINT online_payment_amount_positive CHECK (amount > 0),
    CONSTRAINT online_payment_refund_range CHECK (refunded_amount >= 0 AND refunded_amount <= amount),
    CONSTRAINT online_payment_has_invoices CHECK (cardinality(invoice_ids) > 0)
);

CREATE INDEX online_payment_by_customer ON online_payment (organization_id, customer_id, created_at);
CREATE INDEX online_payment_by_intent ON online_payment (payment_intent_id) WHERE payment_intent_id IS NOT NULL;

-- Handled webhook events. Not tenant data (an event names a Stripe account, not an org), so no RLS.
CREATE TABLE stripe_event (
    event_id    TEXT PRIMARY KEY,
    event_type  TEXT NOT NULL,
    received_at TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- An online payment's ar_payment carries its PaymentIntent: at most one live payment per intent, so a webhook
-- delivered twice can't record the money twice.
ALTER TABLE ar_payment ADD COLUMN stripe_payment_intent_id TEXT;
CREATE UNIQUE INDEX ar_payment_live_intent ON ar_payment (stripe_payment_intent_id)
    WHERE stripe_payment_intent_id IS NOT NULL AND voided_at IS NULL;

-- A refund or lost chargeback in Stripe voids the payment with no user behind it: a void is now marked by its
-- reason (always required), and voided_by_user_id is NULL when the system did it.
ALTER TABLE ar_payment DROP CONSTRAINT ar_payment_void_complete;
ALTER TABLE ar_payment ADD CONSTRAINT ar_payment_void_complete CHECK ((voided_at IS NULL) = (void_reason IS NULL));
ALTER TABLE ar_payment ADD CONSTRAINT ar_payment_void_user CHECK (voided_by_user_id IS NULL OR voided_at IS NOT NULL);

-- RLS, the same tenant policy as every other org table (1_0_20). Grants come from the default privileges.
DO $$
DECLARE
    t text;
BEGIN
    FOREACH t IN ARRAY ARRAY['organization_payment_account', 'online_payment']
    LOOP
        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', t);
        EXECUTE format('ALTER TABLE %I FORCE ROW LEVEL SECURITY', t);
        EXECUTE format('DROP POLICY IF EXISTS %I ON %I', t || '_tenant', t);
        EXECUTE format(
            'CREATE POLICY %I ON %I USING (organization_id = app_current_org()) WITH CHECK (organization_id = app_current_org())',
            t || '_tenant', t);
    END LOOP;
END
$$;

-- A webhook names a Stripe account, not an org: it looks the org up before the tenant is known (read-only).
DROP POLICY IF EXISTS organization_payment_account_unscoped_read ON organization_payment_account;
CREATE POLICY organization_payment_account_unscoped_read ON organization_payment_account FOR SELECT USING (app_unscoped());
