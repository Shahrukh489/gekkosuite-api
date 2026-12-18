-- 1_0_28: shipping addresses for dealers, and the ship-to on dealer orders (docs/easypost.md, step 1 of the build
-- order; also needed by any shipping-label tool).
--
-- Until now a dealer had only a billing address (customer.address_*). A dealer can now have several shipping
-- addresses (a warehouse, a second shop), one of them the default. Staff manage them on the dealer's page; the
-- dealer picks one at checkout.
--
-- The order keeps a COPY of the chosen address (sales_order.ship_to_*), not a reference: editing or deleting a saved
-- address later must never change where an order already placed was going. Older orders and dealers with no saved
-- address have no ship-to; staff can set one from the dealer's addresses on the Shipping page.

CREATE TABLE customer_shipping_address (
    address_id      UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    organization_id UUID NOT NULL REFERENCES organization (organization_id) DEFAULT app_current_org(),
    customer_id     UUID NOT NULL REFERENCES customer (customer_id),
    -- staff's name for it, e.g. "Warehouse", "Main Street shop"
    label           TEXT,
    -- who the package is for (attention line) and the company on the label; at least one of them
    recipient_name  TEXT,
    company         TEXT,
    line1           TEXT NOT NULL,
    line2           TEXT,
    city            TEXT NOT NULL,
    -- for the US, the two-letter state code
    state           TEXT NOT NULL,
    postal_code     TEXT NOT NULL,
    -- ISO 3166-1 alpha-2
    country         TEXT NOT NULL DEFAULT 'US',
    -- carriers want a phone for some services (and for delivery problems)
    phone           TEXT,
    is_default      BOOLEAN NOT NULL DEFAULT FALSE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT customer_shipping_address_recipient CHECK (recipient_name IS NOT NULL OR company IS NOT NULL),
    CONSTRAINT customer_shipping_address_country CHECK (country ~ '^[A-Z]{2}$'),
    CONSTRAINT customer_shipping_address_lengths CHECK (
        length(line1) BETWEEN 1 AND 200 AND (line2 IS NULL OR length(line2) BETWEEN 1 AND 200)
        AND length(city) BETWEEN 1 AND 100 AND length(state) BETWEEN 1 AND 100 AND length(postal_code) BETWEEN 1 AND 20
        AND (label IS NULL OR length(label) BETWEEN 1 AND 100) AND (recipient_name IS NULL OR length(recipient_name) BETWEEN 1 AND 200)
        AND (company IS NULL OR length(company) BETWEEN 1 AND 200) AND (phone IS NULL OR length(phone) BETWEEN 1 AND 40))
);

CREATE INDEX customer_shipping_address_by_customer ON customer_shipping_address (customer_id);
-- at most one default per dealer
CREATE UNIQUE INDEX customer_shipping_address_one_default ON customer_shipping_address (customer_id) WHERE is_default;

-- Same rules as customer_contact: the address's org is its customer's, and only a BUSINESS customer has one.
CREATE OR REPLACE FUNCTION customer_shipping_address_check_customer() RETURNS trigger AS $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM customer c
        WHERE c.customer_id = NEW.customer_id
          AND c.organization_id = NEW.organization_id
          AND c.customer_type = 'BUSINESS'
    ) THEN
        RAISE EXCEPTION 'A shipping address must belong to a BUSINESS customer of the same organization';
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER customer_shipping_address_check_customer BEFORE INSERT OR UPDATE OF customer_id, organization_id ON customer_shipping_address
    FOR EACH ROW EXECUTE FUNCTION customer_shipping_address_check_customer();

-- RLS, the same tenant policy as every other org table (1_0_20). Grants come from the default privileges.
ALTER TABLE customer_shipping_address ENABLE ROW LEVEL SECURITY;
ALTER TABLE customer_shipping_address FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS customer_shipping_address_tenant ON customer_shipping_address;
CREATE POLICY customer_shipping_address_tenant ON customer_shipping_address
    USING (organization_id = app_current_org()) WITH CHECK (organization_id = app_current_org());

-- The order's ship-to: a copy of the address at the time it was chosen.
ALTER TABLE sales_order ADD COLUMN ship_to_recipient_name TEXT;
ALTER TABLE sales_order ADD COLUMN ship_to_company TEXT;
ALTER TABLE sales_order ADD COLUMN ship_to_line1 TEXT;
ALTER TABLE sales_order ADD COLUMN ship_to_line2 TEXT;
ALTER TABLE sales_order ADD COLUMN ship_to_city TEXT;
ALTER TABLE sales_order ADD COLUMN ship_to_state TEXT;
ALTER TABLE sales_order ADD COLUMN ship_to_postal_code TEXT;
ALTER TABLE sales_order ADD COLUMN ship_to_country TEXT;
ALTER TABLE sales_order ADD COLUMN ship_to_phone TEXT;
-- all of the required parts, or none
ALTER TABLE sales_order ADD CONSTRAINT sales_order_ship_to_complete CHECK (
    (ship_to_line1 IS NULL AND ship_to_city IS NULL AND ship_to_state IS NULL AND ship_to_postal_code IS NULL AND ship_to_country IS NULL
        AND ship_to_line2 IS NULL AND ship_to_recipient_name IS NULL AND ship_to_company IS NULL AND ship_to_phone IS NULL)
    OR (ship_to_line1 IS NOT NULL AND ship_to_city IS NOT NULL AND ship_to_state IS NOT NULL AND ship_to_postal_code IS NOT NULL AND ship_to_country IS NOT NULL
        AND (ship_to_recipient_name IS NOT NULL OR ship_to_company IS NOT NULL)));
-- only dealer-portal orders are shipped; a register sale never has a ship-to
ALTER TABLE sales_order ADD CONSTRAINT sales_order_ship_to_dealer_only CHECK (ship_to_line1 IS NULL OR channel = 'DEALER_PORTAL');
