-- ============================================================================
-- V1.0.11 — B2B customers and dealer-portal accounts. Migrates docs/customers.md's
-- shared customer model (customer / customer_business_detail / customer_contact)
-- plus the fields docs/dealer-portal.md's "Schema additions" puts on top of it.
-- This is step 1 of that doc's build order: schema only — no service, endpoint,
-- or UI uses these tables yet.
--
-- Deviations from the docs, and why:
--   - customer has no store_credit_balance. V1.0.10 put the balance on
--     store_customer (the table the POS actually uses); a second balance here
--     could only drift from it. Move it when store_customer is folded into
--     customer, not before.
--   - customer_contact carries organization_id. docs/customers.md leaves it off,
--     but every other tenant-owned row in this schema carries its tenant
--     (CLAUDE.md), and the contact is what a dealer logs in as — the dealer
--     pipeline resolves the tenant from it on every request.
--   - billing_terms is CHECK-constrained to the four documented values rather
--     than free text, so a typo can't become a new "term".
--   - customer email uniqueness ignores case and soft-deleted rows, so a
--     deleted account's email can be reused.
--
-- Left to the service layer (docs/dealer-portal.md "Enforced invariant" —
-- service check first, the triggers below are the backstop):
--   - only a BUSINESS customer's contacts may get portal access (password_hash)
--   - a customer's home store and a contact's organization must match the
--     customer's own organization
-- ============================================================================

CREATE TYPE customer_type AS ENUM ('INDIVIDUAL', 'BUSINESS');

-- A customer recognized org-wide — a person (INDIVIDUAL) or a company (BUSINESS). Not yet linked to
-- store_customer: the POS keeps writing store_customer exactly as before.
CREATE TABLE customer (
    customer_id                      UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    -- the tenant this customer belongs to
    organization_id                  UUID NOT NULL REFERENCES organization (organization_id),
    -- INDIVIDUAL | BUSINESS — decides whether customer_business_detail / customer_contact apply
    customer_type                    customer_type NOT NULL DEFAULT 'INDIVIDUAL',
    -- display name: the person's name, or the business's trade name
    name                             TEXT NOT NULL,
    -- primary email — for a BUSINESS usually a shared inbox (orders@), not one employee's
    email                            TEXT,
    phone                            TEXT,
    -- billing address — invoicing (B2B) and tax jurisdiction on receipts
    address_line1                    TEXT,
    address_line2                    TEXT,
    city                             TEXT,
    state                            TEXT,
    postal_code                      TEXT,
    country                          TEXT,
    -- INDIVIDUAL-only, age-restricted sales. Sensitive PII: collect only when a store sells
    -- age-restricted goods (docs/customers.md, Compliance)
    date_of_birth                    DATE,
    -- tax exemption is only valid with a certificate on file and unexpired — checkout must check the
    -- expiry, not just the flag (docs/customers.md, Compliance)
    tax_exempt                       BOOLEAN NOT NULL DEFAULT FALSE,
    tax_exemption_certificate_number TEXT,
    tax_exemption_expires_at         TIMESTAMPTZ,
    -- consent to marketing, with when it was given — the timestamp is what makes it defensible
    marketing_opt_in                 BOOLEAN NOT NULL DEFAULT FALSE,
    marketing_opt_in_at              TIMESTAMPTZ,
    -- docs/dealer-portal.md: the store whose catalog/stock/price a portal dealer orders from. NULL for a
    -- customer who doesn't order through the portal
    home_store_id                    UUID REFERENCES store (store_id),
    -- free-text staff notes about the account
    notes                            TEXT,
    is_active                        BOOLEAN NOT NULL DEFAULT TRUE,
    created_at                       TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at                       TIMESTAMPTZ NOT NULL DEFAULT now(),
    is_deleted                       BOOLEAN NOT NULL DEFAULT FALSE,
    deleted_at                       TIMESTAMPTZ,
    -- a certificate number is what makes an exemption auditable; the flag alone isn't enough
    CONSTRAINT customer_tax_exempt_needs_certificate CHECK (NOT tax_exempt OR tax_exemption_certificate_number IS NOT NULL),
    CONSTRAINT customer_marketing_opt_in_needs_timestamp CHECK (NOT marketing_opt_in OR marketing_opt_in_at IS NOT NULL),
    CONSTRAINT customer_deleted_at_matches_flag CHECK (is_deleted = (deleted_at IS NOT NULL))
);
CREATE INDEX customer_organization_id_idx ON customer (organization_id);
-- one live customer per email per org (docs/customers.md: email is the identity key)
CREATE UNIQUE INDEX customer_email_per_org ON customer (organization_id, lower(email)) WHERE email IS NOT NULL AND NOT is_deleted;

-- BUSINESS-only fields, 1:1 with a BUSINESS customer — an INDIVIDUAL has no row here.
CREATE TABLE customer_business_detail (
    customer_id             UUID PRIMARY KEY REFERENCES customer (customer_id),
    -- registered legal name; may differ from the display name (a "doing business as" name)
    legal_business_name     TEXT NOT NULL,
    -- EIN or equivalent — invoicing, 1099s, verifying a resale certificate is this business's
    tax_id                  TEXT,
    -- how the account is invoiced when not paying at the till
    billing_terms           TEXT NOT NULL DEFAULT 'DUE_ON_RECEIPT',
    -- trade credit the account may carry; NULL = no credit extended
    credit_limit            NUMERIC(12, 2),
    -- whether a sale must reference the customer's own PO number
    purchase_order_required BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT customer_business_detail_billing_terms CHECK (billing_terms IN ('DUE_ON_RECEIPT', 'NET_15', 'NET_30', 'NET_60')),
    CONSTRAINT customer_business_detail_credit_limit_not_negative CHECK (credit_limit IS NULL OR credit_limit >= 0)
);

-- The people authorized to buy on a BUSINESS account. A contact with a password_hash can log in to the
-- dealer portal; NULL means no portal access (docs/dealer-portal.md: password_hash IS NOT NULL *is*
-- "has portal access" — there's no separate flag to drift). Deactivated, never hard-deleted, so their
-- order history stays attributable.
CREATE TABLE customer_contact (
    customer_contact_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    customer_id         UUID NOT NULL REFERENCES customer (customer_id),
    -- the tenant — always the customer's own (enforced by trigger below)
    organization_id     UUID NOT NULL REFERENCES organization (organization_id),
    name                TEXT NOT NULL,
    -- e.g. 'Purchasing Manager'
    title               TEXT,
    -- also the portal login when password_hash is set
    email               TEXT,
    phone               TEXT,
    -- the one person to call about the account
    is_primary          BOOLEAN NOT NULL DEFAULT FALSE,
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    -- portal credential: a hash only, same PasswordHasher as user_account.password — never plaintext
    password_hash       TEXT,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
    is_deleted          BOOLEAN NOT NULL DEFAULT FALSE,
    deleted_at          TIMESTAMPTZ,
    -- a portal login needs an email to log in with
    CONSTRAINT customer_contact_portal_access_needs_email CHECK (password_hash IS NULL OR email IS NOT NULL),
    CONSTRAINT customer_contact_deleted_at_matches_flag CHECK (is_deleted = (deleted_at IS NOT NULL))
);
CREATE INDEX customer_contact_customer_id_idx ON customer_contact (customer_id);
CREATE INDEX customer_contact_organization_id_idx ON customer_contact (organization_id);
-- at most one live primary contact per account
CREATE UNIQUE INDEX customer_contact_one_primary ON customer_contact (customer_id) WHERE is_primary AND NOT is_deleted;
-- The portal login is email + password with no organization picked first, so one email can hold only
-- one live portal login across the whole system. (A dealer buying from two orgs would need a second
-- email — see docs/dealer-portal.md, open questions.)
CREATE UNIQUE INDEX customer_contact_one_portal_login_per_email ON customer_contact (lower(email)) WHERE password_hash IS NOT NULL AND NOT is_deleted;

-- Backstop for customer_contact: its organization must be its customer's, it may only sit on a
-- BUSINESS customer, and (so) only a BUSINESS customer's contact can hold portal access.
CREATE FUNCTION customer_contact_check_customer() RETURNS trigger AS $$
DECLARE
    parent customer%ROWTYPE;
BEGIN
    SELECT * INTO parent FROM customer WHERE customer_id = NEW.customer_id;

    IF parent.organization_id <> NEW.organization_id THEN
        RAISE EXCEPTION 'customer_contact % must belong to its customer''s organization', NEW.customer_contact_id;
    END IF;

    IF parent.customer_type <> 'BUSINESS' THEN
        RAISE EXCEPTION 'customer_contact % can only belong to a BUSINESS customer', NEW.customer_contact_id;
    END IF;

    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER customer_contact_check_customer
    BEFORE INSERT OR UPDATE OF customer_id, organization_id ON customer_contact
    FOR EACH ROW EXECUTE FUNCTION customer_contact_check_customer();

-- Backstop for customer: a home store must be in the customer's own organization, and a customer with
-- live contacts can't stop being BUSINESS (that would leave contacts — possibly with portal access — on
-- an INDIVIDUAL).
CREATE FUNCTION customer_check_consistency() RETURNS trigger AS $$
BEGIN
    IF NEW.home_store_id IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM store WHERE store_id = NEW.home_store_id AND organization_id = NEW.organization_id) THEN
        RAISE EXCEPTION 'customer % home store must belong to its own organization', NEW.customer_id;
    END IF;

    IF TG_OP = 'UPDATE'
       AND OLD.customer_type = 'BUSINESS' AND NEW.customer_type <> 'BUSINESS'
       AND EXISTS (SELECT 1 FROM customer_contact WHERE customer_id = NEW.customer_id AND NOT is_deleted) THEN
        RAISE EXCEPTION 'customer % has contacts, so it must stay BUSINESS', NEW.customer_id;
    END IF;

    IF TG_OP = 'UPDATE' AND OLD.organization_id <> NEW.organization_id THEN
        RAISE EXCEPTION 'customer % cannot move to another organization', NEW.customer_id;
    END IF;

    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER customer_check_consistency
    BEFORE INSERT OR UPDATE OF home_store_id, customer_type, organization_id ON customer
    FOR EACH ROW EXECUTE FUNCTION customer_check_consistency();

-- A business detail row only exists for a BUSINESS customer.
CREATE FUNCTION customer_business_detail_check_type() RETURNS trigger AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM customer WHERE customer_id = NEW.customer_id AND customer_type = 'BUSINESS') THEN
        RAISE EXCEPTION 'customer_business_detail requires a BUSINESS customer (%)', NEW.customer_id;
    END IF;

    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER customer_business_detail_check_type
    BEFORE INSERT OR UPDATE OF customer_id ON customer_business_detail
    FOR EACH ROW EXECUTE FUNCTION customer_business_detail_check_type();

-- docs/dealer-portal.md: a dealer order is a real sales_order (same stock-decrement path as a POS sale),
-- placed by a customer_contact instead of rung up by staff. Existing rows are all POS sales.
CREATE TYPE sales_channel AS ENUM ('POS', 'DEALER_PORTAL');

ALTER TABLE sales_order
    ADD COLUMN channel sales_channel NOT NULL DEFAULT 'POS',
    -- the BUSINESS customer the dealer order is for
    ADD COLUMN customer_id UUID REFERENCES customer (customer_id),
    -- the contact who placed it through the portal
    ADD COLUMN placed_by_contact_id UUID REFERENCES customer_contact (customer_contact_id),
    -- a dealer order always names its customer and contact; a POS sale is never placed by a contact
    ADD CONSTRAINT sales_order_channel_fields CHECK (
        (channel = 'DEALER_PORTAL' AND customer_id IS NOT NULL AND placed_by_contact_id IS NOT NULL)
        OR (channel = 'POS' AND placed_by_contact_id IS NULL)
    );

CREATE INDEX sales_order_customer_id_idx ON sales_order (customer_id) WHERE customer_id IS NOT NULL;
