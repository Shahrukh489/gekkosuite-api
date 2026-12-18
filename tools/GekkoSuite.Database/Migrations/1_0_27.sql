-- 1_0_27: an org's EasyPost connection for buying shipping labels (docs/easypost.md, step 1).
--
-- Each organization connects its OWN EasyPost account: postage and EasyPost's fees are charged to the client,
-- never to GekkoSuite. EasyPost has no OAuth for apps, so for now the client pastes their API key; later a Forge
-- partner account will create the client's account and hand us its key instead (same row, same use).
--
-- The key can spend the client's postage money, so it is stored ENCRYPTED (AES-256-GCM in the API, key from the
-- SECRETS_ENCRYPTION_KEY env var, bound to the org so a copied row won't decrypt for another org). It is never
-- returned by any endpoint; staff only see its last four characters.

CREATE TABLE organization_shipping_account (
    organization_id      UUID PRIMARY KEY REFERENCES organization (organization_id) DEFAULT app_current_org(),
    -- only EASYPOST for now; a column so another provider (e.g. Shippo) can be added without a new table
    provider             TEXT NOT NULL DEFAULT 'EASYPOST',
    -- version byte + nonce + tag + ciphertext, see SecretProtector
    api_key_encrypted    BYTEA NOT NULL,
    -- the last four characters, so staff can tell which key is connected
    api_key_last4        TEXT NOT NULL,
    -- an EasyPost test key (EZTK...): labels are free and not real
    test_mode            BOOLEAN NOT NULL,
    -- the EasyPost account (user_...), its name and email, as EasyPost returned them when the key was checked
    provider_account_id  TEXT,
    account_name         TEXT,
    account_email        TEXT,
    connected_at         TIMESTAMPTZ NOT NULL DEFAULT now(),
    connected_by_user_id UUID REFERENCES user_account (user_id),
    updated_at           TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT organization_shipping_account_provider CHECK (provider IN ('EASYPOST')),
    CONSTRAINT organization_shipping_account_key_size CHECK (octet_length(api_key_encrypted) BETWEEN 30 AND 1024),
    CONSTRAINT organization_shipping_account_last4 CHECK (length(api_key_last4) = 4)
);

-- RLS, the same tenant policy as every other org table (1_0_20). Grants come from the default privileges.
ALTER TABLE organization_shipping_account ENABLE ROW LEVEL SECURITY;
ALTER TABLE organization_shipping_account FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS organization_shipping_account_tenant ON organization_shipping_account;
CREATE POLICY organization_shipping_account_tenant ON organization_shipping_account
    USING (organization_id = app_current_org()) WITH CHECK (organization_id = app_current_org());
