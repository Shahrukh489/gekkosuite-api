-- ============================================================================
-- V1.0.13 — set-password links. Replaces "staff read a temporary password to the
-- new person" (docs/auth.md Security Review Notes: no invite-email flow) with an
-- emailed one-time link, for both staff accounts (user_account) and dealer-portal
-- logins (customer_contact, docs/dealer-portal.md).
--
-- Only a SHA-256 hash of the link's secret is stored: the secret itself exists
-- only in the email (and, if sending failed, once in the staff response), so a
-- database read can't be turned into working links. A link is single-use and
-- expires; issuing a new one for an account voids that account's older ones.
-- ============================================================================

CREATE TYPE account_setup_purpose AS ENUM ('STAFF_INVITE', 'DEALER_INVITE');

CREATE TABLE account_setup_token (
    account_setup_token_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    -- SHA-256 of the secret in the link, hex — never the secret itself
    token_hash             TEXT NOT NULL UNIQUE,
    purpose                account_setup_purpose NOT NULL,
    -- the tenant; always the target account's own
    organization_id        UUID NOT NULL REFERENCES organization (organization_id),
    -- exactly one target: a staff user (STAFF_INVITE) or a dealer contact (DEALER_INVITE)
    user_id                UUID REFERENCES user_account (user_id),
    customer_contact_id    UUID REFERENCES customer_contact (customer_contact_id),
    -- who sent it (staff), for the audit trail; NULL if the sender is later removed
    created_by_user_id     UUID REFERENCES user_account (user_id),
    created_at             TIMESTAMPTZ NOT NULL DEFAULT now(),
    expires_at             TIMESTAMPTZ NOT NULL,
    -- set when the link is used, or when a newer link for the same account replaces it
    used_at                TIMESTAMPTZ,
    CONSTRAINT account_setup_token_one_target CHECK (
        (purpose = 'STAFF_INVITE' AND user_id IS NOT NULL AND customer_contact_id IS NULL)
        OR (purpose = 'DEALER_INVITE' AND customer_contact_id IS NOT NULL AND user_id IS NULL)
    ),
    CONSTRAINT account_setup_token_expires_after_created CHECK (expires_at > created_at)
);
CREATE INDEX account_setup_token_user_id_idx ON account_setup_token (user_id) WHERE user_id IS NOT NULL;
CREATE INDEX account_setup_token_contact_id_idx ON account_setup_token (customer_contact_id) WHERE customer_contact_id IS NOT NULL;
