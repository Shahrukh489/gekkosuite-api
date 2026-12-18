-- 1_0_25: PO number and note on dealer orders (docs/dealer-portal.md, "Review and confirmation").
--
-- The dealer can give its own purchase-order number (printed on the invoice, so its accounts team can match the
-- bill) and a note to the supplier when placing an order. A dealer whose customer_business_detail has
-- purchase_order_required must give a PO number (enforced by DealerService; the column itself stays optional,
-- since register sales and older orders have none).

ALTER TABLE sales_order ADD COLUMN purchase_order_number TEXT;
ALTER TABLE sales_order ADD COLUMN dealer_note TEXT;
ALTER TABLE sales_order ADD CONSTRAINT sales_order_purchase_order_number_length CHECK (purchase_order_number IS NULL OR length(purchase_order_number) BETWEEN 1 AND 50);
ALTER TABLE sales_order ADD CONSTRAINT sales_order_dealer_note_length CHECK (dealer_note IS NULL OR length(dealer_note) BETWEEN 1 AND 1000);
-- Only dealer-portal orders carry them; a register sale never does.
ALTER TABLE sales_order ADD CONSTRAINT sales_order_dealer_fields_dealer_only CHECK ((purchase_order_number IS NULL AND dealer_note IS NULL) OR channel = 'DEALER_PORTAL');
