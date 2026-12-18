-- ============================================================================
-- V1.0.10 — returns / refunds, plus store credit. Extends docs/database.md's
-- sales_order_return / sales_order_return_product sketch (docs/returns.md
-- Phase 1) with what the real schema actually has today.
--
-- Deviation from docs/returns.md's Phase 1a: that plan put store_credit_balance
-- on a shared, org-wide `customer` table. That table was never migrated —
-- docs/customers.md's shared-customer model is still just a plan, and even
-- the older/more-mature product-sharing feature never got its toggle built
-- (see ProductRepository.cs's comment on organization.allow_share_products
-- not existing). Building shared-customer sharing from scratch to support
-- this would be a large, separate feature with no precedent in this codebase
-- to build on. So store_credit_balance lands on store_customer instead:
-- credit is earned and spent at the same store, not portable org-wide. If
-- customer sharing is ever built for real, this can migrate onto the shared
-- table the same way the doc originally intended.
-- ============================================================================

ALTER TABLE store_customer
    ADD COLUMN store_credit_balance NUMERIC(12, 2) NOT NULL DEFAULT 0;

-- Lifecycle of a return. v1 only ever writes COMPLETED directly (see
-- sales_order_return below) — PENDING/VOIDED are kept in the enum for the
-- approval-step/void-action Phase 4 work docs/returns.md describes, so a
-- later migration doesn't have to widen this type.
CREATE TYPE return_status AS ENUM ('PENDING', 'COMPLETED', 'VOIDED');

-- How the refund was paid out. Independent of the original sale's tender —
-- staff can choose any method regardless of how the customer originally paid.
-- STORE_CREDIT doesn't hand back money — it credits store_customer.store_credit_balance instead.
CREATE TYPE refund_method AS ENUM ('CASH', 'CARD', 'STORE_CREDIT');

-- A return processed against a prior completed sale. Same-store only: a sale can only be returned at
-- the store it was made at (store_id here always matches sales_order.store_id for order_id).
CREATE TABLE sales_order_return (
    return_id             UUID PRIMARY KEY,
    store_id              UUID NOT NULL REFERENCES store (store_id),
    organization_id        UUID NOT NULL REFERENCES organization (organization_id),
    order_id               UUID NOT NULL REFERENCES sales_order (order_id),
    -- who processed it (the cashier/manager at the till — order:refund gates this regardless of who)
    processed_by_user_id  UUID REFERENCES user_account (user_id),
    status                 return_status NOT NULL,
    reason                 TEXT,
    -- CASH | CARD | STORE_CREDIT — null only while PENDING (unused in v1, always set at creation)
    refund_method           refund_method,
    -- sum of the returned lines' refund_amount, plus a proportional share of the original sale's tax
    refund_total            NUMERIC(12, 2) NOT NULL DEFAULT 0,
    created_at              TIMESTAMPTZ NOT NULL,
    -- stamped when status moves to COMPLETED — the moment restocking/refund/credit actually happen
    completed_at            TIMESTAMPTZ
);
CREATE INDEX ON sales_order_return (store_id);
CREATE INDEX ON sales_order_return (order_id);

-- One line of a return: a store_product coming back, how many units, and what it refunds for.
CREATE TABLE sales_order_return_product (
    return_id         UUID NOT NULL REFERENCES sales_order_return (return_id),
    store_product_id  UUID NOT NULL REFERENCES store_product (store_product_id),
    quantity          INTEGER NOT NULL,
    -- snapshot of the original order line's unit_price (pre-tax) — never read live from store_product
    sold_price        NUMERIC(12, 2) NOT NULL,
    -- sold_price * quantity, pre-tax — refund_total on the header adds the proportional tax on top
    refund_amount     NUMERIC(12, 2) NOT NULL DEFAULT 0,
    -- resellable items go back into store_product.stock; damaged/write-off ones don't (per-line, not a
    -- default for the whole return)
    restock           BOOLEAN NOT NULL DEFAULT TRUE,
    PRIMARY KEY (return_id, store_product_id)
);
