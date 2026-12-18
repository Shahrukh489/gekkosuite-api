-- 1_0_26: shipments for dealer orders (docs/shipments.md).
--
-- Staff record each package or delivery sent for a dealer order: the carrier, its tracking number, the day it
-- went out, an optional note and up to 5 photos (the packed box, the label, proof of delivery). An order can have
-- several shipments (split or backordered deliveries). The dealer sees them on the order in the portal and is
-- emailed when one is added.
--
-- Photos are shrunk on upload (at most 1600 px, JPEG) and kept in the database, like organization logos
-- (docs/branding.md): a few hundred KB each, small at this scale. Move them to object storage if volume grows.

CREATE TABLE shipment (
    shipment_id        UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    organization_id    UUID NOT NULL REFERENCES organization (organization_id) DEFAULT app_current_org(),
    order_id           UUID NOT NULL REFERENCES sales_order (order_id),
    -- USPS, UPS, FEDEX, DHL or OTHER (local delivery, freight, pickup)
    carrier            TEXT NOT NULL,
    -- optional: a local delivery or pickup has none
    tracking_number    TEXT,
    shipped_on         DATE NOT NULL,
    note               TEXT,
    created_by_user_id UUID REFERENCES user_account (user_id),
    created_at         TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at         TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT shipment_carrier CHECK (carrier IN ('USPS', 'UPS', 'FEDEX', 'DHL', 'OTHER')),
    CONSTRAINT shipment_tracking_number_length CHECK (tracking_number IS NULL OR length(tracking_number) BETWEEN 1 AND 100),
    CONSTRAINT shipment_note_length CHECK (note IS NULL OR length(note) BETWEEN 1 AND 1000)
);

CREATE INDEX shipment_by_order ON shipment (order_id, shipped_on);

CREATE TABLE shipment_photo (
    photo_id        UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    organization_id UUID NOT NULL REFERENCES organization (organization_id) DEFAULT app_current_org(),
    shipment_id     UUID NOT NULL REFERENCES shipment (shipment_id) ON DELETE CASCADE,
    image           BYTEA NOT NULL,
    content_type    TEXT NOT NULL,
    width           INTEGER NOT NULL,
    height          INTEGER NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT shipment_photo_content_type CHECK (content_type IN ('image/jpeg')),
    CONSTRAINT shipment_photo_size CHECK (width BETWEEN 1 AND 1600 AND height BETWEEN 1 AND 1600),
    -- well under this after re-encoding; a backstop against a bug storing the raw upload
    CONSTRAINT shipment_photo_bytes CHECK (octet_length(image) <= 2097152)
);

CREATE INDEX shipment_photo_by_shipment ON shipment_photo (shipment_id, created_at);

-- Shipments only belong to dealer-portal orders of the same org (the register hands goods over the counter).
CREATE OR REPLACE FUNCTION shipment_check_order() RETURNS trigger AS $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM sales_order o
        WHERE o.order_id = NEW.order_id
          AND o.organization_id = NEW.organization_id
          AND o.channel = 'DEALER_PORTAL'
    ) THEN
        RAISE EXCEPTION 'A shipment must belong to a dealer-portal order of the same organization';
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER shipment_check_order BEFORE INSERT OR UPDATE OF order_id, organization_id ON shipment
    FOR EACH ROW EXECUTE FUNCTION shipment_check_order();

-- A photo belongs to a shipment of the same org.
CREATE OR REPLACE FUNCTION shipment_photo_check_shipment() RETURNS trigger AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM shipment s WHERE s.shipment_id = NEW.shipment_id AND s.organization_id = NEW.organization_id) THEN
        RAISE EXCEPTION 'A shipment photo must belong to a shipment of the same organization';
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER shipment_photo_check_shipment BEFORE INSERT OR UPDATE OF shipment_id, organization_id ON shipment_photo
    FOR EACH ROW EXECUTE FUNCTION shipment_photo_check_shipment();

-- RLS, the same tenant policy as every other org table (1_0_20). Grants come from the default privileges.
DO $$
DECLARE
    t text;
BEGIN
    FOREACH t IN ARRAY ARRAY['shipment', 'shipment_photo']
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
