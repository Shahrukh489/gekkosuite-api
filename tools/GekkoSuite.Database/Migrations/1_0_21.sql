-- 1_0_21: self-service "Forgot password?" for staff and dealers (docs/next-steps.md §6).
--
-- Reuses account_setup_token (1_0_13): same hashed one-time secret, same /set-password pages; two new
-- purposes so a reset is told apart from an invite (shorter lifetime, different email, audit trail).
-- created_by_user_id was already nullable: a self-service link has no staff sender.

ALTER TYPE account_setup_purpose ADD VALUE IF NOT EXISTS 'STAFF_RESET';
ALTER TYPE account_setup_purpose ADD VALUE IF NOT EXISTS 'DEALER_RESET';

-- Compared as text: a new enum value can't be used as an enum literal in the transaction that added it.
ALTER TABLE account_setup_token DROP CONSTRAINT account_setup_token_one_target;
ALTER TABLE account_setup_token ADD CONSTRAINT account_setup_token_one_target CHECK (
    (purpose::text IN ('STAFF_INVITE', 'STAFF_RESET') AND user_id IS NOT NULL AND customer_contact_id IS NULL)
    OR (purpose::text IN ('DEALER_INVITE', 'DEALER_RESET') AND customer_contact_id IS NOT NULL AND user_id IS NULL)
);
