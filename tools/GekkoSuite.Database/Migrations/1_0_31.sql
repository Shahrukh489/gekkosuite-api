-- 1_0_31: the system roles and permissions, as a migration (docs/next-steps.md, going live).
--
-- Until now these rows existed only in local/mock_data.sql, so a fresh production database had no roles and no
-- permissions, and nobody could do anything. They're global (not owned by any organization): the permission
-- catalogue the API checks, the three built-in roles (Org Admin, Manager, Cashier) and what each role grants.
--
-- Idempotent: rows that already exist (a local database built from mock_data.sql) are left as they are, so it is
-- safe everywhere. From now on, a new permission goes in a new migration like this one, not only in mock data.

INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000001', 'organization', 'read', 'Read the organization record and billing state', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000002', 'user', 'create', 'Create a user (login only, no membership)', TRUE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000003', 'sales_order', 'create', 'Ring up a sale', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000004', 'product', 'read', 'View products', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000005', 'product', 'edit', 'Edit products and stock', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000006', 'order', 'refund', 'Refund an order', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000007', 'store', 'read', 'View a store record and its features', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000008', 'role', 'read', 'List roles and view the permissions a role grants', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000009', 'store', 'list', 'List the organization''s stores (roster)', TRUE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000010', 'role', 'list', 'List the organization''s assignable roles', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000011', 'user', 'list', 'List the users on a store''s staff roster', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000012', 'user', 'read', 'View one user''s record and memberships', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000013', 'product', 'list', 'List a store''s products (its catalog)', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000014', 'customer', 'list', 'List a store''s customers (its roster)', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000015', 'dashboard', 'read', 'View the dashboard', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000016', 'order', 'list', 'List a store''s sales receipts (completed orders)', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000017', 'order', 'read', 'View one sales receipt (order) and its line items', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000018', 'user', 'update', 'Edit a user''s profile and account status', TRUE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000019', 'customer', 'create', 'Add a customer at a store', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000020', 'product', 'create', 'Add a product at a store', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000021', 'supplier', 'list', 'List the org''s suppliers', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000022', 'supplier', 'read', 'View one supplier', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000023', 'supplier', 'create', 'Add a supplier', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000024', 'supplier', 'edit', 'Edit a supplier''s details', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000025', 'purchase_order', 'list', 'List the org''s purchase orders', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000026', 'purchase_order', 'read', 'View one purchase order and its lines', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000027', 'purchase_order', 'create', 'Create/edit a draft purchase order', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000029', 'purchase_order', 'receive', 'Check in a shipment against an ordered purchase order', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000030', 'purchase_order', 'cancel', 'Cancel a draft or ordered purchase order', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000031', 'register', 'open', 'Open a store''s register for the day, with a counted float', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000032', 'register', 'close', 'Close a store''s register, with a counted total', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000033', 'business_customer', 'list', 'List the org''s business (dealer) customers', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000034', 'business_customer', 'read', 'View one business customer and its contacts', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000035', 'business_customer', 'create', 'Add a business (dealer) customer', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000036', 'business_customer', 'edit', 'Edit a business customer and its contacts', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000037', 'business_customer', 'portal_access', 'Grant, reset or revoke a contact''s dealer-portal login', TRUE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000038', 'organization', 'edit', 'Change the organization''s branding (logo)', TRUE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000039', 'business_customer', 'record_payment', 'Record or void a dealer''s payments against its invoices', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000040', 'business_customer', 'approve_order', 'Approve or decline dealer orders that are over the credit limit', FALSE) ON CONFLICT (permission_id) DO NOTHING;
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000041', 'dealer_order', 'ship', 'Record shipments (tracking numbers and photos) on dealer orders', FALSE) ON CONFLICT (permission_id) DO NOTHING;

INSERT INTO role (role_id, name, description, is_managed, organization_id, scope, created_at, updated_at) VALUES ('40000000-0000-0000-0000-000000000003', 'Org Admin', 'Full administrative access', TRUE, NULL, 'ORGANIZATION', now(), now()) ON CONFLICT (role_id) DO NOTHING;
INSERT INTO role (role_id, name, description, is_managed, organization_id, scope, created_at, updated_at) VALUES ('40000000-0000-0000-0000-000000000004', 'Cashier', 'Ring up sales', TRUE, NULL, 'STORE', now(), now()) ON CONFLICT (role_id) DO NOTHING;
INSERT INTO role (role_id, name, description, is_managed, organization_id, scope, created_at, updated_at) VALUES ('40000000-0000-0000-0000-000000000005', 'Manager', 'Run a store', TRUE, NULL, 'STORE', now(), now()) ON CONFLICT (role_id) DO NOTHING;

INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000001') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000002') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000003') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000004') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000005') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000007') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000008') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000009') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000010') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000011') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000012') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000013') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000014') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000015') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000016') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000017') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000018') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000019') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000020') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000021') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000022') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000023') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000024') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000025') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000026') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000027') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000029') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000030') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000031') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000032') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000033') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000034') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000035') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000036') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000037') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000038') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000039') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000040') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000041') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000003') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000004') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000007') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000013') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000014') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000016') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000017') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000019') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000031') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000032') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000003') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000004') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000005') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000006') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000007') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000008') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000010') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000011') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000013') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000014') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000015') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000016') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000017') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000019') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000020') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000021') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000025') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000026') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000027') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000029') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000030') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000031') ON CONFLICT DO NOTHING;
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000032') ON CONFLICT DO NOTHING;

-- The plan catalog: the Essentials plan and the features it includes (what local/seed-lumen-labz.mjs subscribes an
-- organization to). Was only in local/mock_data.sql.
INSERT INTO offering (offering_id, type, name, description, price_per_store, is_active) VALUES ('60000000-0000-0000-0000-000000000001', 'PLAN', 'Essentials', 'The base plan — everything a store needs to start selling', 50.00, TRUE) ON CONFLICT (offering_id) DO NOTHING;
INSERT INTO feature (feature_id, code, label, scope, description) VALUES ('70000000-0000-0000-0000-000000000001', 'multi_store', 'Multi-store', 'ORGANIZATION', 'Run more than one store under the organization') ON CONFLICT (feature_id) DO NOTHING;
INSERT INTO feature (feature_id, code, label, scope, description) VALUES ('70000000-0000-0000-0000-000000000002', 'cross_store_reports', 'Cross-store reports', 'ORGANIZATION', 'Reporting across every store in the organization') ON CONFLICT (feature_id) DO NOTHING;
INSERT INTO feature (feature_id, code, label, scope, description) VALUES ('70000000-0000-0000-0000-000000000003', 'store_reports', 'Store reports', 'STORE', 'Sales and inventory reports for a single store') ON CONFLICT (feature_id) DO NOTHING;
INSERT INTO feature (feature_id, code, label, scope, description) VALUES ('70000000-0000-0000-0000-000000000004', 'returns', 'Returns', 'STORE', 'Process customer returns and refunds') ON CONFLICT (feature_id) DO NOTHING;
INSERT INTO offering_feature (offering_id, feature_id) VALUES ('60000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000001') ON CONFLICT DO NOTHING;
INSERT INTO offering_feature (offering_id, feature_id) VALUES ('60000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000002') ON CONFLICT DO NOTHING;
INSERT INTO offering_feature (offering_id, feature_id) VALUES ('60000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000003') ON CONFLICT DO NOTHING;
INSERT INTO offering_feature (offering_id, feature_id) VALUES ('60000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000004') ON CONFLICT DO NOTHING;
