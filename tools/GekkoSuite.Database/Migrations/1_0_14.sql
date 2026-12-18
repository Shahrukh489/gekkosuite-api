-- ============================================================================
-- V1.0.14 — dealer orders are charged on account (docs/dealer-portal.md, Build
-- order step 5). A dealer-portal order isn't paid at a register: it's billed to
-- the dealer's account under its customer_business_detail.billing_terms. ACCOUNT
-- is its own payment method so it never lands in a register's cash or card
-- totals, which filter on CASH / CARD explicitly.
--
-- Only DealerService writes ACCOUNT (always with channel = 'DEALER_PORTAL'); the
-- POS rejects it. A CHECK tying the two together can't go in this migration: a
-- value added by ALTER TYPE can't be referenced in the transaction that adds it.
-- ============================================================================

ALTER TYPE payment_method ADD VALUE IF NOT EXISTS 'ACCOUNT';
