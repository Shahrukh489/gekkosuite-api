-- ============================================================================
-- V1.0.12 — dealer-portal login lockout. docs/dealer-portal.md, Security notes:
-- the dealer login is the system's first public-facing one, so brute-force
-- protection is not optional for v1. Per-IP rate limiting lives in the API; this
-- adds the per-account half — consecutive failed passwords lock the login for a
-- while, so spreading attempts across many IPs doesn't help.
-- ============================================================================

ALTER TABLE customer_contact
    -- wrong passwords since the last successful sign-in (reset to 0 on success)
    ADD COLUMN failed_login_attempts INTEGER NOT NULL DEFAULT 0,
    -- while set and in the future, the portal login is refused even with the right password
    ADD COLUMN locked_until TIMESTAMPTZ,
    ADD CONSTRAINT customer_contact_failed_login_attempts_not_negative CHECK (failed_login_attempts >= 0);
