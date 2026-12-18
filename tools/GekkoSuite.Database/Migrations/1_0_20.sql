-- 1_0_20: Row-Level Security — the tenant-isolation floor (docs/database.md, "Row-Level Security").
--
-- Shape (one per table, on purpose):
--   * The tenant is the ORGANIZATION. Every tenant table only shows rows whose organization_id equals the
--     transaction's app.current_org (set with set_config(..., true) = SET LOCAL by BaseRepository).
--     Store-level narrowing stays in the app (a store is not a tenant).
--   * Child/line tables get their own organization_id too (step 1 below), filled automatically, and a
--     composite FK makes it equal the parent's. Why not check the parent in the policy instead: the
--     repositories insert parent + lines in ONE statement (WITH ins_order AS (INSERT ...) INSERT INTO
--     sales_order_product ...), and a statement can't see its own inserted rows, so a parent-lookup policy
--     rejects every such insert.
--   * Nothing set → no rows (app_current_org() is NULL, and NULL = x is never true). Fails closed.
--   * The pre-tenant lookups (login by email, set-password token, dealer login across orgs, public logo)
--     set app.unscoped = 'on' in a READ ONLY transaction; that opens SELECT only, on the tables they read.
--   * Global catalog tables (permission, offering, feature, offering_feature) have no tenant and no RLS.
--
-- The API must connect as gekkosuite_app (non-superuser, non-owner) or all of this is silently skipped.
-- This migration creates it NOLOGIN; give it a login + password out of band, never in a migration:
--     ALTER ROLE gekkosuite_app LOGIN PASSWORD '...';
-- A new tenant table in a later migration needs organization_id + ENABLE/FORCE + a policy (grants are
-- automatic, see "The app role").

-- ---------------------------------------------------------------------------------------------
-- Session helpers
-- ---------------------------------------------------------------------------------------------
CREATE OR REPLACE FUNCTION app_current_org() RETURNS uuid
    LANGUAGE sql STABLE
AS $$ SELECT NULLIF(current_setting('app.current_org', true), '')::uuid $$;

CREATE OR REPLACE FUNCTION app_unscoped() RETURNS boolean
    LANGUAGE sql STABLE
AS $$ SELECT coalesce(current_setting('app.unscoped', true), '') = 'on' $$;

-- Fallback for child rows inserted with no app.current_org (seed scripts run as the migration role):
-- copy organization_id from the parent. TG_ARGV: parent table, parent key column, child key column.
CREATE OR REPLACE FUNCTION fill_organization_from_parent() RETURNS trigger
    LANGUAGE plpgsql
AS $$
BEGIN
    IF NEW.organization_id IS NULL THEN
        EXECUTE format('SELECT organization_id FROM %I WHERE %I = $1', TG_ARGV[0], TG_ARGV[1])
            INTO NEW.organization_id
            USING (to_jsonb(NEW) ->> TG_ARGV[2])::uuid;
    END IF;
    RETURN NEW;
END
$$;

-- ---------------------------------------------------------------------------------------------
-- 1. organization_id on child tables (before any RLS, so the backfill sees every row)
-- ---------------------------------------------------------------------------------------------
DO $$
DECLARE
    c record;
BEGIN
    FOR c IN SELECT * FROM (VALUES
        ('ar_payment_allocation',      'payment_id',         'ar_payment',         'payment_id'),
        ('customer_business_detail',   'customer_id',        'customer',           'customer_id'),
        ('inventory_check_product',    'inventory_check_id', 'inventory_check',    'inventory_check_id'),
        ('membership_assignment',      'membership_id',      'membership',         'membership_id'),
        ('price_tier_product',         'price_tier_id',      'price_tier',         'price_tier_id'),
        ('purchase_order_product',     'purchase_order_id',  'purchase_order',     'purchase_order_id'),
        ('sales_order_payment',        'order_id',           'sales_order',        'order_id'),
        ('sales_order_product',        'order_id',           'sales_order',        'order_id'),
        ('sales_order_return_product', 'return_id',          'sales_order_return', 'return_id')
    ) AS v(child, child_col, parent, parent_col)
    LOOP
        EXECUTE format('ALTER TABLE %I ADD COLUMN IF NOT EXISTS organization_id uuid', c.child);
        EXECUTE format(
            'UPDATE %1$I ch SET organization_id = p.organization_id FROM %3$I p WHERE p.%4$I = ch.%2$I AND ch.organization_id IS NULL',
            c.child, c.child_col, c.parent, c.parent_col);
        EXECUTE format('ALTER TABLE %I ALTER COLUMN organization_id SET DEFAULT app_current_org()', c.child);
        EXECUTE format('ALTER TABLE %I ALTER COLUMN organization_id SET NOT NULL', c.child);

        -- The composite FK target: the parent's (key, organization_id) pair.
        IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = c.parent || '_key_org_unique') THEN
            EXECUTE format('ALTER TABLE %I ADD CONSTRAINT %I UNIQUE (%I, organization_id)',
                c.parent, c.parent || '_key_org_unique', c.parent_col);
        END IF;
        -- A line can only ever belong to its parent's organization.
        IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = c.child || '_parent_org_fk') THEN
            EXECUTE format('ALTER TABLE %I ADD CONSTRAINT %I FOREIGN KEY (%I, organization_id) REFERENCES %I (%I, organization_id)',
                c.child, c.child || '_parent_org_fk', c.child_col, c.parent, c.parent_col);
        END IF;

        EXECUTE format('DROP TRIGGER IF EXISTS %I ON %I', c.child || '_fill_org', c.child);
        EXECUTE format(
            'CREATE TRIGGER %I BEFORE INSERT ON %I FOR EACH ROW EXECUTE FUNCTION fill_organization_from_parent(%L, %L, %L)',
            c.child || '_fill_org', c.child, c.parent, c.parent_col, c.child_col);
    END LOOP;
END
$$;

-- ---------------------------------------------------------------------------------------------
-- 2. The app role
-- ---------------------------------------------------------------------------------------------
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'gekkosuite_app') THEN
        CREATE ROLE gekkosuite_app NOLOGIN NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
    END IF;
END
$$;

GRANT USAGE ON SCHEMA public TO gekkosuite_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO gekkosuite_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO gekkosuite_app;
REVOKE ALL ON schemaversions FROM gekkosuite_app;
-- Tables created later by the migration role get the same grants automatically.
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO gekkosuite_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO gekkosuite_app;

-- ---------------------------------------------------------------------------------------------
-- 3. Tenant policies: every table with organization_id (child tables included, after step 1)
-- ---------------------------------------------------------------------------------------------
DO $$
DECLARE
    t text;
BEGIN
    FOREACH t IN ARRAY ARRAY[
        'account_setup_token', 'ar_invoice', 'ar_payment', 'customer', 'customer_contact',
        'inventory_check', 'membership', 'organization', 'organization_logo', 'price_tier', 'product',
        'purchase_order', 'register_session', 'sales_order', 'sales_order_return', 'store',
        'store_customer', 'store_product', 'store_product_group', 'subscription', 'supplier', 'user_account',
        'ar_payment_allocation', 'customer_business_detail', 'inventory_check_product', 'membership_assignment',
        'price_tier_product', 'purchase_order_product', 'sales_order_payment', 'sales_order_product',
        'sales_order_return_product'
    ]
    LOOP
        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', t);
        EXECUTE format('ALTER TABLE %I FORCE ROW LEVEL SECURITY', t);
        EXECUTE format('DROP POLICY IF EXISTS %I ON %I', t || '_tenant', t);
        EXECUTE format(
            'CREATE POLICY %I ON %I USING (organization_id = app_current_org()) WITH CHECK (organization_id = app_current_org())',
            t || '_tenant', t);
    END LOOP;
END
$$;

-- Pre-tenant lookups: read-only, only these tables, only when app.unscoped is on.
DO $$
DECLARE
    t text;
BEGIN
    FOREACH t IN ARRAY ARRAY[
        'user_account', 'account_setup_token', 'organization', 'customer_contact', 'customer', 'store',
        'organization_logo'
    ]
    LOOP
        EXECUTE format('DROP POLICY IF EXISTS %I ON %I', t || '_unscoped_read', t);
        EXECUTE format('CREATE POLICY %I ON %I FOR SELECT USING (app_unscoped())', t || '_unscoped_read', t);
    END LOOP;
END
$$;

-- ---------------------------------------------------------------------------------------------
-- 4. role: system roles (organization_id NULL) are readable by every org but writable by none.
--    role_permission has no organization_id (system roles have none to give it), so it checks the role;
--    nothing inserts a role and its permissions in one statement.
-- ---------------------------------------------------------------------------------------------
ALTER TABLE role ENABLE ROW LEVEL SECURITY;
ALTER TABLE role FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS role_tenant ON role;
CREATE POLICY role_tenant ON role
    USING (organization_id IS NULL OR organization_id = app_current_org())
    WITH CHECK (organization_id = app_current_org());

ALTER TABLE role_permission ENABLE ROW LEVEL SECURITY;
ALTER TABLE role_permission FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS role_permission_read ON role_permission;
DROP POLICY IF EXISTS role_permission_write ON role_permission;
CREATE POLICY role_permission_read ON role_permission FOR SELECT
    USING (EXISTS (SELECT 1 FROM role r WHERE r.role_id = role_permission.role_id));
CREATE POLICY role_permission_write ON role_permission FOR ALL
    USING (EXISTS (SELECT 1 FROM role r WHERE r.role_id = role_permission.role_id
                   AND r.organization_id = app_current_org()))
    WITH CHECK (EXISTS (SELECT 1 FROM role r WHERE r.role_id = role_permission.role_id
                        AND r.organization_id = app_current_org()));
