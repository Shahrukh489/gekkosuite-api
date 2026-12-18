-- ============================================================================
-- V1.0.5 — inventory checks (stocktakes). Gives product.md's fourth stock-flow,
-- "manual correction — staff edits the product directly, set to whatever they
-- enter", an audit trail: a header + line-item pattern (same shape as
-- purchase/sales/return flows) where staff record what they physically
-- counted, and completing the check applies it to store_product.stock in one
-- transaction. See docs/inventory.md for the full plan and scope decisions.
-- ============================================================================

-- Lifecycle of a check. OPEN = counting in progress, nothing applied to stock
-- yet; COMPLETED = counted quantities applied to store_product.stock; VOIDED =
-- abandoned, never applied.
CREATE TYPE inventory_check_status AS ENUM ('OPEN', 'COMPLETED', 'VOIDED');

CREATE TABLE inventory_check (
    -- check id
    inventory_check_id    UUID PRIMARY KEY,
    -- the store this stocktake belongs to (stock is always per-store — product.md)
    store_id               UUID NOT NULL REFERENCES store (store_id),
    -- the owning org (the tenant boundary — stamped for RLS)
    organization_id        UUID NOT NULL REFERENCES organization (organization_id),
    -- OPEN | COMPLETED | VOIDED
    status                 inventory_check_status NOT NULL,
    -- optional label, e.g. "Beverages aisle recount"
    name                   VARCHAR(256),
    -- who started the count
    started_by_user_id     UUID NOT NULL REFERENCES user_account (user_id),
    -- who completed it; NULL until status = COMPLETED
    completed_by_user_id   UUID REFERENCES user_account (user_id),
    -- when the check was started (stored UTC)
    created_at             TIMESTAMPTZ NOT NULL,
    -- when it was completed (stored UTC); NULL until status = COMPLETED
    completed_at           TIMESTAMPTZ
);
CREATE INDEX ON inventory_check (store_id);

CREATE TABLE inventory_check_product (
    -- the check this counted line belongs to
    inventory_check_id  UUID NOT NULL REFERENCES inventory_check (inventory_check_id),
    -- the product being counted
    store_product_id    UUID NOT NULL REFERENCES store_product (store_product_id),
    -- snapshot of store_product.stock at the moment this line was first added — display-only, used to
    -- show the discrepancy to staff. Never touched again after the line's initial insert.
    expected_qty         INTEGER NOT NULL,
    -- what staff physically counted; the value actually applied to store_product.stock on completion
    counted_qty          INTEGER NOT NULL,
    -- optional free-text note per line (e.g. "box damaged", "found in back room")
    note                 TEXT,
    -- when this line was last counted/edited (stored UTC)
    counted_at           TIMESTAMPTZ NOT NULL,
    PRIMARY KEY (inventory_check_id, store_product_id)
);
