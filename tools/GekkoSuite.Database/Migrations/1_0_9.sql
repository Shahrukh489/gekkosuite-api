-- ============================================================================
-- V1.0.9 — split payment. A sale can now be paid with more than one tender
-- (e.g. cash + card against one total). sales_order.payment_method stays as
-- a fast-path summary (widened with a SPLIT value); the real per-tender
-- breakdown always lives in the new sales_order_payment table below, one
-- row per tender, even for a plain single-tender sale. See docs/payments.md.
--
-- Note: a new enum value can't be used in the same transaction that added
-- it. The backfill below never writes 'SPLIT' (it only copies existing
-- CASH/CARD values), so that restriction doesn't apply to this file either
-- way — flagged here since it's easy to trip on with enum-widening
-- migrations in general. Applied directly via `psql -f`, same as 1_0_8.sql,
-- since the migration tool's journal is desynced from schema_combined.sql
-- having been applied directly rather than through it.
-- ============================================================================

ALTER TYPE payment_method ADD VALUE 'SPLIT';

-- One row per tender applied to an order. Every order gets at least one row
-- here, even a plain single-tender sale — sales_order.payment_method is a
-- fast-path summary, this table is the one place a line's actual
-- method/amount is authoritative.
CREATE TABLE sales_order_payment (
    sales_order_payment_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    order_id                UUID NOT NULL REFERENCES sales_order (order_id),
    -- CASH or CARD only here, never SPLIT — that value only ever appears on sales_order.payment_method
    payment_method          payment_method NOT NULL,
    amount                  NUMERIC(12, 2) NOT NULL,
    -- cash-only: what was physically handed over, for change-due; NULL for card
    tendered                NUMERIC(12, 2)
);
CREATE INDEX ON sales_order_payment (order_id);

-- Backfill: every existing sale was single-tender, so each gets exactly one payment row equal to its
-- total. tendered is left NULL — no historical tendered/change data was ever stored to backfill.
INSERT INTO sales_order_payment (order_id, payment_method, amount, tendered)
SELECT order_id, payment_method, total, NULL
FROM sales_order;
