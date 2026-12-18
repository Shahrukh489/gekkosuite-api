-- 1_0_30: ship or pickup on dealer orders (docs/easypost.md).
--
-- At checkout the dealer chooses how the order gets to them: SHIP (to one of its addresses, required) or PICKUP (at
-- the store the order comes from; no address). Staff can switch it later if the dealer asks. A pickup order never
-- has a ship-to.
--
-- Dealer orders placed before this are marked SHIP (they were all meant to be shipped). Register sales have none.

ALTER TABLE sales_order ADD COLUMN fulfillment_method TEXT;

UPDATE sales_order SET fulfillment_method = 'SHIP' WHERE channel = 'DEALER_PORTAL';

ALTER TABLE sales_order ADD CONSTRAINT sales_order_fulfillment_method CHECK (fulfillment_method IS NULL OR fulfillment_method IN ('SHIP', 'PICKUP'));
ALTER TABLE sales_order ADD CONSTRAINT sales_order_fulfillment_dealer_only CHECK (fulfillment_method IS NULL OR channel = 'DEALER_PORTAL');
ALTER TABLE sales_order ADD CONSTRAINT sales_order_pickup_has_no_ship_to CHECK (fulfillment_method IS DISTINCT FROM 'PICKUP' OR ship_to_line1 IS NULL);
