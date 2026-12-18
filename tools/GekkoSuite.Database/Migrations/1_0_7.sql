-- ============================================================================
-- V1.0.7 — simplify purchase orders to a direct shipment check-in. A shipment
-- has already arrived at the store by the time anyone opens this screen —
-- there's no separate "place order with the supplier" step to model, and
-- nothing to compare a receipt against. A manager logs what's in the box
-- (product, quantity, cost) and checks it in; that single action is what
-- updates stock. Drops the ORDERED status and the quantity/received_quantity
-- split — quantity now *is* what arrived.
-- ============================================================================

-- Any order still sitting in the now-removed ORDERED status goes back to DRAFT — under the new
-- model that's "not yet checked in", which is exactly what ORDERED meant here.
UPDATE purchase_order SET status = 'DRAFT' WHERE status = 'ORDERED';

ALTER TABLE purchase_order_product DROP COLUMN received_quantity;
