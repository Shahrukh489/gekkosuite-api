-- ============================================================================
-- V1.0.6 — suppliers and purchase orders (shipment receiving). Extends the
-- schema sketch in docs/database.md with a real receiving step: staff record
-- what actually arrived per line (received_quantity), separate from what was
-- ordered (quantity), so a short/over shipment shows as a discrepancy instead
-- of silently trusting the order. Completing receipt applies received_quantity
-- (not quantity) to store_product.stock in one transaction. Purchase orders
-- are v1-scoped to one store (store_id NOT NULL) — see docs plan for the lean.
-- ============================================================================

-- Lifecycle of a purchase order. DRAFT = being built (lines still editable);
-- ORDERED = placed with the supplier, lines locked, awaiting delivery;
-- RECEIVED = shipment checked in, stock updated; CANCELLED = voided, never
-- touches stock.
CREATE TYPE purchase_order_status AS ENUM ('DRAFT', 'ORDERED', 'RECEIVED', 'CANCELLED');

-- A supplier (vendor). Org-level — the org holds the vendor relationships and does all buying.
CREATE TABLE supplier (
    -- supplier id
    supplier_id     UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    -- owning org (the tenant)
    organization_id UUID NOT NULL REFERENCES organization (organization_id),
    -- vendor display name (required)
    name            TEXT NOT NULL,
    -- optional notes about the supplier
    description     TEXT,
    -- vendor contact email
    email           TEXT,
    -- vendor contact phone (TEXT: '+', spaces, extensions)
    phone           TEXT,
    -- when the supplier was added (stored UTC)
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    -- soft-delete flag; TRUE = removed but kept for history
    is_deleted      BOOLEAN NOT NULL DEFAULT FALSE,
    -- when it was soft-deleted (stored UTC); NULL while active
    deleted_at      TIMESTAMPTZ
);
CREATE INDEX ON supplier (organization_id);

-- A purchase order: the org buys inventory from a supplier for one store (v1 — see plan).
CREATE TABLE purchase_order (
    -- purchase order id
    purchase_order_id    UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    -- owning org (the tenant); the money always belongs to the org
    organization_id       UUID NOT NULL REFERENCES organization (organization_id),
    -- the store this order's stock lands at (v1: always set, one store per PO)
    store_id               UUID NOT NULL REFERENCES store (store_id),
    -- the supplier bought from
    supplier_id            UUID NOT NULL REFERENCES supplier (supplier_id),
    -- the org user who created it
    created_by_user_id    UUID REFERENCES user_account (user_id),
    -- why/what (shown to store admins when attributed)
    description            TEXT,
    -- DRAFT | ORDERED | RECEIVED | CANCELLED
    status                  purchase_order_status NOT NULL DEFAULT 'DRAFT',
    -- order total (sum of line unit_cost x quantity), kept in sync on every line write
    total                   NUMERIC(12, 2) NOT NULL DEFAULT 0,
    -- when the purchase was created (stored UTC)
    created_at              TIMESTAMPTZ NOT NULL DEFAULT now(),
    -- who checked the shipment in; NULL until status = RECEIVED
    received_by_user_id   UUID REFERENCES user_account (user_id),
    -- when it was received (stored UTC); NULL until status = RECEIVED
    received_at             TIMESTAMPTZ
);
CREATE INDEX ON purchase_order (organization_id);
CREATE INDEX ON purchase_order (store_id);

-- Line items on a purchase order: which store product, how many ordered, at what cost, and
-- (once received) how many actually arrived.
CREATE TABLE purchase_order_product (
    -- the purchase order this line belongs to
    purchase_order_id  UUID NOT NULL REFERENCES purchase_order (purchase_order_id),
    -- the store product being bought (stock lands at that store)
    store_product_id   UUID NOT NULL REFERENCES store_product (store_product_id),
    -- how many units were ordered
    quantity            INTEGER NOT NULL,
    -- cost per unit (what the org paid the supplier)
    unit_cost            NUMERIC(12, 2) NOT NULL,
    -- how many units actually arrived; NULL until the order is received, then this (not
    -- quantity) is what gets added to store_product.stock — catches short/over shipments
    received_quantity   INTEGER,
    -- one row per product per purchase order
    PRIMARY KEY (purchase_order_id, store_product_id)
);
