-- ============================================================================
-- V1.0.16 — a dealer-portal email is unique per organization, not globally.
--
-- 1_0_11 made an email usable as a portal login once in the whole system, so a
-- person who buys from two suppliers on GekkoSuite (two organizations) could only
-- ever be given portal access by one of them. Now each organization may give the
-- same email one portal login. Within an org it is still one: two contacts of the
-- same org can't share a login email.
--
-- Sign-in handles the overlap (DealerAuthService.LoginAsync): the password is
-- checked against each of the email's logins, and if it matches logins in more
-- than one organization the dealer picks which one to sign in to.
-- ============================================================================

DROP INDEX customer_contact_one_portal_login_per_email;

CREATE UNIQUE INDEX customer_contact_one_portal_login_per_org_email
    ON customer_contact (organization_id, lower(email))
    WHERE password_hash IS NOT NULL AND NOT is_deleted;
