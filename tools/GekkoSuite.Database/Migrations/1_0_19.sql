-- ============================================================================
-- V1.0.19 — dealer orders over the credit limit wait for staff approval
-- (docs/accounts-receivable.md, step 2).
--
-- When a dealer with a credit limit places an order that would take what it owes
-- (account balance + orders already awaiting approval + this order) over that
-- limit, the order is placed OPEN with approval_status PENDING instead of
-- COMPLETED. Its stock is held (decremented as usual), but it is not an invoice
-- yet and counts in no sales figures (those read COMPLETED only).
--
--   approve → COMPLETED, approval_status APPROVED, invoice created (dated that day)
--   decline → VOIDED,    approval_status REJECTED, held stock put back
--
-- approval_status is NULL for every order that never needed approval.
-- ============================================================================

ALTER TABLE sales_order
    ADD COLUMN approval_status              TEXT,
    -- why it needed approval, shown to staff (e.g. the balance, order and limit)
    ADD COLUMN approval_reason              TEXT,
    ADD COLUMN approval_decided_at          TIMESTAMPTZ,
    ADD COLUMN approval_decided_by_user_id  UUID REFERENCES user_account (user_id),
    -- staff's note on the decision; a decline's reason is shown to the dealer
    ADD COLUMN approval_note                TEXT,
    ADD CONSTRAINT sales_order_approval_status CHECK (approval_status IN ('PENDING', 'APPROVED', 'REJECTED')),
    -- a pending order is always OPEN, and only dealer orders go through approval
    ADD CONSTRAINT sales_order_pending_is_open CHECK (approval_status IS DISTINCT FROM 'PENDING' OR status = 'OPEN'),
    ADD CONSTRAINT sales_order_approval_dealer_only CHECK (approval_status IS NULL OR channel = 'DEALER_PORTAL'),
    ADD CONSTRAINT sales_order_approval_decided CHECK ((approval_status IN ('APPROVED', 'REJECTED')) = (approval_decided_at IS NOT NULL));

CREATE INDEX sales_order_pending_approval ON sales_order (organization_id, created_at) WHERE approval_status = 'PENDING';
