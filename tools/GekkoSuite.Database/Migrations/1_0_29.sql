-- 1_0_29: shipping labels bought through EasyPost (docs/easypost.md, step 3).
--
-- Staff can now buy a label on a dealer order instead of typing a tracking number: GekkoSuite asks the org's own
-- EasyPost account for rates, buys the one chosen, and records the shipment with its tracking number automatically.
-- The shipment row says where it came from and keeps what's needed to reprint or void the label.

ALTER TABLE shipment ADD COLUMN source TEXT NOT NULL DEFAULT 'MANUAL';
-- EasyPost's shipment id (shp_...): the handle to reprint, refund or track it
ALTER TABLE shipment ADD COLUMN easypost_shipment_id TEXT;
-- what was bought, e.g. "USPS GroundAdvantage"; staff-only, like the price
ALTER TABLE shipment ADD COLUMN label_service TEXT;
-- what the label cost the org (charged to its EasyPost account, not by GekkoSuite)
ALTER TABLE shipment ADD COLUMN postage_amount NUMERIC(10, 2);
-- EasyPost's hosted label file (4x6 PDF)
ALTER TABLE shipment ADD COLUMN label_url TEXT;

ALTER TABLE shipment ADD CONSTRAINT shipment_source CHECK (source IN ('MANUAL', 'EASYPOST'));
ALTER TABLE shipment ADD CONSTRAINT shipment_easypost_fields CHECK (source <> 'EASYPOST' OR (easypost_shipment_id IS NOT NULL AND label_url IS NOT NULL));
ALTER TABLE shipment ADD CONSTRAINT shipment_postage_not_negative CHECK (postage_amount IS NULL OR postage_amount >= 0);

-- One EasyPost shipment is one label: recording it twice (a double-click, a retry) fails here.
CREATE UNIQUE INDEX shipment_easypost_shipment_id ON shipment (easypost_shipment_id) WHERE easypost_shipment_id IS NOT NULL;
