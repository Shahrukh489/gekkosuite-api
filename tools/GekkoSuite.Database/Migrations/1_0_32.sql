-- 1_0_32: the platform console (docs/platform-console.md): GekkoSuite's own operators, who onboard client
-- organizations and see how each one is doing.
--
-- A platform admin is NOT a user_account: it belongs to no organization, holds no membership and no role, and
-- signs in with its own token type (its own key, issuer and audience), so a client's staff login can never reach
-- the console and a console login can never act inside a client's app.
--
-- No RLS change: the console never reads across tenants in one query. It lists organizations through the
-- read-only app.unscoped path (organization is already open to it, 1_0_20) and then reads each organization's
-- figures with that organization stamped as app.current_org, exactly like the client's own screens. Onboarding a
-- new organization stamps the NEW organization's id, so its rows pass the ordinary tenant WITH CHECK.

CREATE TABLE IF NOT EXISTS platform_admin (
    platform_admin_id      UUID PRIMARY KEY,
    -- login identifier, stored lowercased
    email                  VARCHAR(254) NOT NULL UNIQUE,
    -- shown in the console and the audit log
    name                   VARCHAR(128) NOT NULL,
    -- Argon2id "salt:hash" (PasswordHasher); '!' never verifies, so a new admin can only get in through the
    -- set-password link
    password_hash          VARCHAR(512) NOT NULL,
    is_active              BOOLEAN NOT NULL DEFAULT TRUE,
    -- brute-force protection, as for dealer logins: locks for a while after repeated wrong passwords
    failed_login_attempts  INT NOT NULL DEFAULT 0,
    locked_until           TIMESTAMPTZ,
    last_login_at          TIMESTAMPTZ,
    -- one-time set-password link: only the SHA-256 of its secret is kept, cleared once used
    setup_token_hash       VARCHAR(64),
    setup_token_expires_at TIMESTAMPTZ,
    created_at             TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at             TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT platform_admin_email_lower CHECK (email = lower(email)),
    CONSTRAINT platform_admin_setup_token_pair CHECK ((setup_token_hash IS NULL) = (setup_token_expires_at IS NULL))
);

CREATE UNIQUE INDEX IF NOT EXISTS platform_admin_setup_token_hash ON platform_admin (setup_token_hash) WHERE setup_token_hash IS NOT NULL;

-- Everything a platform admin changes, newest first. Not tenant data (an organization never sees it), so no RLS.
CREATE TABLE IF NOT EXISTS platform_audit_log (
    platform_audit_log_id UUID PRIMARY KEY,
    platform_admin_id     UUID NOT NULL REFERENCES platform_admin (platform_admin_id),
    -- e.g. ORGANIZATION_CREATED, OWNER_INVITE_SENT
    action                VARCHAR(64) NOT NULL,
    -- the organization acted on, when there is one (no FK: the log must outlive anything it mentions)
    organization_id       UUID,
    -- what was done, for a person reading the log
    details               JSONB,
    created_at            TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS platform_audit_log_created_at ON platform_audit_log (created_at DESC);
CREATE INDEX IF NOT EXISTS platform_audit_log_organization ON platform_audit_log (organization_id, created_at DESC);

-- Usage insight: when each staff login and dealer login last signed in.
ALTER TABLE user_account ADD COLUMN IF NOT EXISTS last_login_at TIMESTAMPTZ;
ALTER TABLE customer_contact ADD COLUMN IF NOT EXISTS last_login_at TIMESTAMPTZ;

-- Grants come from 1_0_20's default privileges; repeated here so the migration is self-evident.
GRANT SELECT, INSERT, UPDATE, DELETE ON platform_admin, platform_audit_log TO gekkosuite_app;
