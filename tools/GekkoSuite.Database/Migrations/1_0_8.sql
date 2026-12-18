-- ============================================================================
-- V1.0.8 — register sessions. A store's cash register can now be opened for
-- the day with a counted starting float and closed with a counted final
-- total, so the Sell page can gate on "has this store's register been
-- opened today" instead of allowing a sale unconditionally. Scoped to the
-- session itself only — no per-cashier shift tracking yet (docs/register.md
-- deliberately scoped that out of v1). See docs/register.md for the plan.
-- ============================================================================

-- OPEN = the register is currently active for the day; CLOSED = counted and ended.
CREATE TYPE register_session_status AS ENUM ('OPEN', 'CLOSED');

-- One open-to-close cycle for a store's register.
CREATE TABLE register_session (
    -- register session id
    register_session_id       UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    -- the store this register belongs to
    store_id                  UUID NOT NULL REFERENCES store (store_id),
    -- the owning org (tenant stamp, for RLS)
    organization_id           UUID NOT NULL REFERENCES organization (organization_id),
    -- OPEN | CLOSED
    status                    register_session_status NOT NULL DEFAULT 'OPEN',
    -- the counted starting cash
    opening_float             NUMERIC(12, 2) NOT NULL,
    -- the itemized denomination count that sums to opening_float, e.g. {"penny": 40, "bill_20": 15, ...}
    opening_float_breakdown   JSONB NOT NULL,
    -- who opened it
    opened_by_user_id         UUID REFERENCES user_account (user_id),
    -- when it was opened (stored UTC)
    opened_at                 TIMESTAMPTZ NOT NULL DEFAULT now(),
    -- set only when status moves to CLOSED
    closing_counted_cash      NUMERIC(12, 2),
    closing_counted_breakdown JSONB,
    closed_by_user_id         UUID REFERENCES user_account (user_id),
    closed_at                 TIMESTAMPTZ
);
CREATE INDEX ON register_session (store_id);
-- a store can only have one OPEN register session at a time
CREATE UNIQUE INDEX register_session_one_open_per_store ON register_session (store_id) WHERE status = 'OPEN';
