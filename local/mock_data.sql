INSERT INTO organization (organization_id, name, description, billing_status, created_at, updated_at, is_deleted, deleted_at) VALUES ('11111111-1111-1111-1111-111111111111', 'Dev Org', 'Seeded for local testing', 'ACTIVE', '2026-01-01T00:00:00Z', '2026-01-01T00:00:00Z', FALSE, NULL);


INSERT INTO user_account (user_id, organization_id, email, password, first_name, last_name, phone, is_active, is_org_owner, created_by_user_id, created_at, updated_at, is_deleted, deleted_at) VALUES ('22222222-2222-2222-2222-222222222222', '11111111-1111-1111-1111-111111111111', 'admin@gekkosuite.com', 'fzR6hQsI5Vr6eeTO8qCZLw==:duYlawAZ54cuHXLRDMu4vAUlMu0WDO/+UfC7LobIwK0=', 'Dev', 'User', NULL, TRUE, TRUE, NULL, '2026-01-01T00:00:00Z', '2026-01-01T00:00:00Z', FALSE, NULL);
INSERT INTO user_account (user_id, organization_id, email, password, first_name, last_name, phone, is_active, is_org_owner, created_by_user_id, created_at, updated_at, is_deleted, deleted_at) VALUES ('10000000-0000-0000-0000-000000000003', '11111111-1111-1111-1111-111111111111', 'marcus@gekkosuite.com', 'bmQ2G6/ojp92m1cBFOEkcw==:MzCFYs9YtTb+iv4YoAR1uuaW17EXRrBPAHWC9gVTg3Y=', 'Marcus', 'Joe', '+1 555 0102', TRUE, FALSE, '22222222-2222-2222-2222-222222222222', '2026-01-06T09:05:00Z', '2026-01-06T09:05:00Z', FALSE, NULL);


INSERT INTO store (store_id, organization_id, name, type, description, address, city, state, postal_code, country, currency, phone, email, is_default, created_at, updated_at, is_deleted, deleted_at) VALUES ('20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Downtown', 'PHYSICAL', 'Flagship', '1 Main St', 'Austin', 'TX', '78701', 'US', 'USD', '+1 555 0200', 'downtown@gekkosuite.com', TRUE, '2026-01-05T12:00:00Z', '2026-01-05T12:00:00Z', FALSE, NULL);
INSERT INTO store (store_id, organization_id, name, type, description, address, city, state, postal_code, country, currency, phone, email, is_default, created_at, updated_at, is_deleted, deleted_at) VALUES ('20000000-0000-0000-0000-000000000002', '11111111-1111-1111-1111-111111111111', 'Online', 'ONLINE', 'Web storefront', NULL, NULL, NULL, NULL, 'US', 'USD', NULL, 'shop@gekkosuite.com', FALSE, '2026-01-07T10:00:00Z', '2026-01-07T10:00:00Z', FALSE, NULL);
INSERT INTO store (store_id, organization_id, name, type, description, address, city, state, postal_code, country, currency, phone, email, is_default, created_at, updated_at, is_deleted, deleted_at) VALUES ('20000000-0000-0000-0000-000000000003', '11111111-1111-1111-1111-111111111111', 'Westside', 'PHYSICAL', 'New location, no staff yet', '456 West Ave', 'Austin', 'TX', '78703', 'US', 'USD', NULL, 'westside@gekkosuite.com', FALSE, '2026-01-10T09:00:00Z', '2026-01-10T09:00:00Z', FALSE, NULL);


-- product: the shared, org-level identity (product.md — "How product and store_product connect").
-- Espresso Beans is the one item recognized org-wide here; Downtown and Online each link their own
-- store_product row to it below while still setting their own price/stock/brand.
INSERT INTO product (product_id, organization_id, name, description, category, brand, variant_option_one_name, variant_option_one_value, variant_option_two_name, variant_option_two_value, variant_option_three_name, variant_option_three_value, created_at, updated_at, is_deleted, deleted_at) VALUES ('c0000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Espresso Beans 1kg', 'House blend, whole bean', 'Beverages', 'Gekko Roasters', NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-05T12:00:00Z', '2026-01-05T12:00:00Z', FALSE, NULL);


-- store_product: each store keeps its OWN stock and price (never shared). Downtown and Online carry the
-- same items at different prices/quantities to prove they are per-store. The two Espresso Beans rows
-- link to the same shared `product` above via product_id; every other row here has no shared parent at
-- all (allow_share_products off is the default — product.md), which is the normal case.
INSERT INTO store_product (store_product_id, store_id, organization_id, product_id, name, description, sku, barcode, category, brand, price, cost, stock, reorder_point, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'c0000000-0000-0000-0000-000000000001', 'Espresso Beans 1kg', 'House blend, whole bean', 'BEAN-1KG', '049000028915', 'Beverages', 'Gekko Roasters', 24.00, 11.50, 40, 10, TRUE, 8.25, TRUE, '2026-01-05T12:30:00Z', '2026-01-05T12:30:00Z', FALSE, NULL);
INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000002', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Ceramic Mug', '350ml branded mug', 'MUG-350', '049000028912', 'Drinkware', 12.50, 4.25, 120, TRUE, 8.25, TRUE, '2026-01-05T12:31:00Z', '2026-01-05T12:31:00Z', FALSE, NULL);
INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000003', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Reusable Filter', 'Discontinued line', 'FILT-RE', '049000028917', 'Accessories', 8.00, 3.00, 0, TRUE, 8.25, FALSE, '2026-01-05T12:32:00Z', '2026-01-06T09:00:00Z', FALSE, NULL);
INSERT INTO store_product (store_product_id, store_id, organization_id, product_id, name, description, sku, barcode, category, brand, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000004', '20000000-0000-0000-0000-000000000002', '11111111-1111-1111-1111-111111111111', 'c0000000-0000-0000-0000-000000000001', 'Espresso Beans 1kg', 'House blend, whole bean', 'BEAN-1KG', '049000038915', 'Beverages', 'Gekko Roasters', 26.50, 12.50, 200, TRUE, 8.25, TRUE, '2026-01-07T10:15:00Z', '2026-01-07T10:15:00Z', FALSE, NULL);
INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000005', '20000000-0000-0000-0000-000000000002', '11111111-1111-1111-1111-111111111111', 'Cold Brew Concentrate', '1L bottle, online exclusive', 'CB-1L', '049000038905', 'Beverages', 18.00, 8.00, 75, TRUE, 8.25, TRUE, '2026-01-07T10:16:00Z', '2026-01-07T10:16:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000006', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Croissant', 'Fresh-baked, sold by the dozen', 'CROIS-12', '049000028913', 'Bakery', 3.25, 0.95, 60, TRUE, 8.25, TRUE, '2026-01-05T12:33:00Z', '2026-01-05T12:33:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000007', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Oat Milk 1L', 'Barista edition', 'OAT-1L', '049000028916', 'Beverages', 4.50, 2.10, 90, TRUE, 8.25, TRUE, '2026-01-05T12:34:00Z', '2026-01-05T12:34:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000008', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Travel Tumbler', 'Insulated 500ml steel', 'TUMB-500', '049000028918', 'Drinkware', 22.00, 9.75, 35, TRUE, 8.25, TRUE, '2026-01-05T12:35:00Z', '2026-01-05T12:35:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000009', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Blueberry Muffin', 'Baked daily', 'MUF-BB', '049000028911', 'Bakery', 3.75, 1.10, 48, TRUE, 8.25, TRUE, '2026-01-05T12:36:00Z', '2026-01-05T12:36:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000010', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Drip Coffee Maker', '12-cup programmable', 'DRIP-12', '049000028914', 'Equipment', 59.99, 32.00, 15, TRUE, 8.25, TRUE, '2026-01-05T12:37:00Z', '2026-01-05T12:37:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000011', '20000000-0000-0000-0000-000000000002', '11111111-1111-1111-1111-111111111111', 'Pour-Over Kit', 'Glass dripper + carafe', 'POUR-KIT', '049000038911', 'Equipment', 34.00, 18.00, 50, TRUE, 8.25, TRUE, '2026-01-07T10:17:00Z', '2026-01-07T10:17:00Z', FALSE, NULL);
    -- track_inventory FALSE: a digital gift card is never decremented like a physical good
    INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, track_inventory, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000012', '20000000-0000-0000-0000-000000000002', '11111111-1111-1111-1111-111111111111', 'Gift Card $25', 'Digital delivery', 'GC-25', '049000038912', 'Gift Cards', 25.00, 25.00, 999, FALSE, FALSE, 0, TRUE, '2026-01-07T10:18:00Z', '2026-01-07T10:18:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000013', '20000000-0000-0000-0000-000000000002', '11111111-1111-1111-1111-111111111111', 'Decaf Beans 1kg', 'Swiss water process', 'DECAF-1KG', '049000038913', 'Beverages', 27.00, 13.00, 110, TRUE, 8.25, TRUE, '2026-01-07T10:19:00Z', '2026-01-07T10:19:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000014', '20000000-0000-0000-0000-000000000002', '11111111-1111-1111-1111-111111111111', 'Coffee Subscription', 'Monthly bag, online only', 'SUB-MO', '049000038914', 'Beverages', 32.00, 15.00, 500, TRUE, 8.25, TRUE, '2026-01-07T10:20:00Z', '2026-01-07T10:20:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, barcode, category, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000015', '20000000-0000-0000-0000-000000000002', '11111111-1111-1111-1111-111111111111', 'Ceramic Pour Mug', 'Online-exclusive design', 'MUG-PO', '049000038916', 'Drinkware', 16.00, 6.50, 80, TRUE, 8.25, TRUE, '2026-01-07T10:21:00Z', '2026-01-07T10:21:00Z', FALSE, NULL);

    -- Variant group: a real parent/child relationship (product.md "Variants") — one store_product_group
    -- owns the shared name/description/category/brand and the dimension name ('Flavor'), and the 3
    -- store_product rows below are its variants, linked via group_id and differentiated only by their
    -- own variant_option_one_value.
    INSERT INTO store_product_group (group_id, store_id, organization_id, name, description, category, brand, variant_option_one_name, created_at, updated_at, is_deleted, deleted_at) VALUES ('e0000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Flavored Syrup 750ml', 'Barista pump bottle', 'Beverages', 'Gekko Roasters', 'Flavor', '2026-01-05T12:38:00Z', '2026-01-05T12:38:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, group_id, sku, barcode, variant_option_one_value, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000016', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'e0000000-0000-0000-0000-000000000001', 'SYRUP-VAN', '049000028921', 'Vanilla', 9.50, 3.75, 24, TRUE, 8.25, TRUE, '2026-01-05T12:38:00Z', '2026-01-05T12:38:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, group_id, sku, barcode, variant_option_one_value, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000017', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'e0000000-0000-0000-0000-000000000001', 'SYRUP-CAR', '049000028922', 'Caramel', 9.50, 3.75, 18, TRUE, 8.25, TRUE, '2026-01-05T12:39:00Z', '2026-01-05T12:39:00Z', FALSE, NULL);
    INSERT INTO store_product (store_product_id, store_id, organization_id, group_id, sku, barcode, variant_option_one_value, price, cost, stock, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('a0000000-0000-0000-0000-000000000018', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'e0000000-0000-0000-0000-000000000001', 'SYRUP-HAZ', '049000028923', 'Hazelnut', 9.50, 3.75, 0, TRUE, 8.25, TRUE, '2026-01-05T12:40:00Z', '2026-01-05T12:40:00Z', FALSE, NULL);


-- store_customer: each store keeps its OWN customer roster.
INSERT INTO store_customer (store_customer_id, store_id, organization_id, name, email, phone, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('b0000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Jane Doe', 'jane.doe@example.com', '+1 555 0301', TRUE, '2026-01-06T14:00:00Z', '2026-01-06T14:00:00Z', FALSE, NULL);
INSERT INTO store_customer (store_customer_id, store_id, organization_id, name, email, phone, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('b0000000-0000-0000-0000-000000000002', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Carlos Rivera', 'carlos.rivera@example.com', '+1 555 0302', TRUE, '2026-01-06T15:30:00Z', '2026-01-06T15:30:00Z', FALSE, NULL);
INSERT INTO store_customer (store_customer_id, store_id, organization_id, name, email, phone, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('b0000000-0000-0000-0000-000000000003', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', 'Walk-in (no email)', NULL, NULL, TRUE, '2026-01-08T11:00:00Z', '2026-01-08T11:00:00Z', FALSE, NULL);
INSERT INTO store_customer (store_customer_id, store_id, organization_id, name, email, phone, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('b0000000-0000-0000-0000-000000000004', '20000000-0000-0000-0000-000000000002', '11111111-1111-1111-1111-111111111111', 'Priya Patel', 'priya.patel@example.com', '+1 555 0303', TRUE, '2026-01-07T12:00:00Z', '2026-01-07T12:00:00Z', FALSE, NULL);
INSERT INTO store_customer (store_customer_id, store_id, organization_id, name, email, phone, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('b0000000-0000-0000-0000-000000000005', '20000000-0000-0000-0000-000000000002', '11111111-1111-1111-1111-111111111111', 'Sam Nguyen', 'sam.nguyen@example.com', NULL, TRUE, '2026-01-09T09:45:00Z', '2026-01-09T09:45:00Z', FALSE, NULL);
INSERT INTO store_customer (store_customer_id, store_id, organization_id, name, email, phone, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('b0000000-0000-0000-0000-000000000006', '20000000-0000-0000-0000-000000000002', '11111111-1111-1111-1111-111111111111', 'Former Subscriber', 'former@example.com', NULL, FALSE, '2026-01-07T12:05:00Z', '2026-01-10T08:00:00Z', FALSE, NULL);


INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000001', 'organization', 'read', 'Read the organization record and billing state', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000002', 'user', 'create', 'Create a user (login only, no membership)', TRUE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000003', 'sales_order', 'create', 'Ring up a sale', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000004', 'product', 'read', 'View products', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000005', 'product', 'edit', 'Edit products and stock', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000006', 'order', 'refund', 'Refund an order', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000007', 'store', 'read', 'View a store record and its features', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000008', 'role', 'read', 'List roles and view the permissions a role grants', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000009', 'store', 'list', 'List the organization''s stores (roster)', TRUE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000010', 'role', 'list', 'List the organization''s assignable roles', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000011', 'user', 'list', 'List the users on a store''s staff roster', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000012', 'user', 'read', 'View one user''s record and memberships', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000013', 'product', 'list', 'List a store''s products (its catalog)', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000014', 'customer', 'list', 'List a store''s customers (its roster)', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000015', 'dashboard', 'read', 'View the dashboard', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000016', 'order', 'list', 'List a store''s sales receipts (completed orders)', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000017', 'order', 'read', 'View one sales receipt (order) and its line items', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000018', 'user', 'update', 'Edit a user''s profile and account status', TRUE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000019', 'customer', 'create', 'Add a customer at a store', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000020', 'product', 'create', 'Add a product at a store', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000021', 'supplier', 'list', 'List the org''s suppliers', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000022', 'supplier', 'read', 'View one supplier', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000023', 'supplier', 'create', 'Add a supplier', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000024', 'supplier', 'edit', 'Edit a supplier''s details', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000025', 'purchase_order', 'list', 'List the org''s purchase orders', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000026', 'purchase_order', 'read', 'View one purchase order and its lines', FALSE);
-- Not elevated: purchase orders are a STORE-scoped action (each store manager checks in their own
-- store's shipments), and is_elevated permissions can never sit on a STORE role (docs/auth.md).
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000027', 'purchase_order', 'create', 'Create/edit a draft purchase order', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000029', 'purchase_order', 'receive', 'Check in a shipment, applying it to stock', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000030', 'purchase_order', 'cancel', 'Cancel a draft purchase order', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000031', 'register', 'open', 'Open a store''s register for the day, with a counted float', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000032', 'register', 'close', 'Close a store''s register, with a counted total', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000033', 'business_customer', 'list', 'List the org''s business (dealer) customers', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000034', 'business_customer', 'read', 'View one business customer and its contacts', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000035', 'business_customer', 'create', 'Add a business (dealer) customer', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000036', 'business_customer', 'edit', 'Edit a business customer and its contacts', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000037', 'business_customer', 'portal_access', 'Grant, reset or revoke a contact''s dealer-portal login', TRUE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000038', 'organization', 'edit', 'Change the organization''s branding (logo)', TRUE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000039', 'business_customer', 'record_payment', 'Record or void a dealer''s payments against its invoices', FALSE);
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000040', 'business_customer', 'approve_order', 'Approve or decline dealer orders that are over the credit limit', FALSE);


INSERT INTO role (role_id, name, description, is_managed, organization_id, scope, created_at, updated_at) VALUES ('40000000-0000-0000-0000-000000000003', 'Org Admin', 'Full administrative access', TRUE, NULL, 'ORGANIZATION', '2026-01-01T00:00:00Z', '2026-01-01T00:00:00Z');
INSERT INTO role (role_id, name, description, is_managed, organization_id, scope, created_at, updated_at) VALUES ('40000000-0000-0000-0000-000000000004', 'Cashier', 'Ring up sales', TRUE, NULL, 'STORE', '2026-01-01T00:00:00Z', '2026-01-01T00:00:00Z');
INSERT INTO role (role_id, name, description, is_managed, organization_id, scope, created_at, updated_at) VALUES ('40000000-0000-0000-0000-000000000005', 'Manager', 'Run a store', TRUE, NULL, 'STORE', '2026-01-01T00:00:00Z', '2026-01-01T00:00:00Z');


INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000001');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000002');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000007');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000008');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000009');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000010');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000012');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000013');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000014');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000003');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000004');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000007');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000013');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000014');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000004');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000005');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000006');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000007');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000008');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000010');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000011');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000013');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000014');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000011');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000003');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000003');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000004');
-- register:open / register:close - Cashier and Manager for v1 (docs/register.md: "who can open" was
-- left an open question, defaulting to broad access rather than an unrequested Manager-only gate), plus
-- Org Admin - every other STORE permission a Cashier/Manager holds is already granted to Org Admin too
-- (an ORGANIZATION membership reaches every store, CLAUDE.md), so register access follows that same rule.
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000031');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000032');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000031');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000032');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000031');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000032');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000033');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000034');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000035');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000036');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000037');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000038');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000039');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000040');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000015');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000015');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000015');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000016');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000017');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000016');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000017');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000016');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000017');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000019');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000019');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000019');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000018');
-- product:create — Manager and Org Admin, same holders as product:edit (Cashier sells, doesn't manage the catalog).
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000020');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000020');
-- product:edit was previously granted to Manager only — Org Admin's org-wide reach should include it too.
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000005');

-- Suppliers: the shared vendor directory stays org-managed (Org Admin creates/edits it), but
-- supplier:list is also granted to Manager (STORE role) so store managers can pick a supplier when
-- creating a purchase order — supplier:list is not elevated, so it's valid on either role type.
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000021');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000022');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000023');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000024');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000021');

-- Purchase orders (shipment check-in) — a STORE-scoped action now: each store's Manager logs and
-- checks in their own store's shipments. Org Admin keeps full reach too (an org membership satisfies a
-- STORE-scoped permission check the same way it does for product:edit, inventory checks, etc.).
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000025');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000026');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000027');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000029');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000030');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000025');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000026');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000027');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000029');
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000005', '30000000-0000-0000-0000-000000000030');


INSERT INTO membership (membership_id, user_id, scope, organization_id, store_id, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('50000000-0000-0000-0000-000000000001', '22222222-2222-2222-2222-222222222222', 'ORGANIZATION', '11111111-1111-1111-1111-111111111111', NULL, TRUE, '2026-01-01T00:00:00Z', '2026-01-01T00:00:00Z', FALSE, NULL);
INSERT INTO membership (membership_id, user_id, scope, organization_id, store_id, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('50000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000003', 'STORE', '11111111-1111-1111-1111-111111111111', '20000000-0000-0000-0000-000000000001', TRUE, '2026-01-06T09:05:00Z', '2026-01-06T09:05:00Z', FALSE, NULL);
INSERT INTO membership (membership_id, user_id, scope, organization_id, store_id, is_active, created_at, updated_at, is_deleted, deleted_at) VALUES ('50000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000003', 'STORE', '11111111-1111-1111-1111-111111111111', '20000000-0000-0000-0000-000000000002', TRUE, '2026-01-08T09:05:00Z', '2026-01-08T09:05:00Z', FALSE, NULL);


INSERT INTO membership_assignment (assignment_id, membership_id, role_id, assigned_at, assigned_by_user_id, expires_at) VALUES ('90000000-0000-0000-0000-000000000001', '50000000-0000-0000-0000-000000000001', '40000000-0000-0000-0000-000000000003', '2026-01-01T00:00:00Z', '22222222-2222-2222-2222-222222222222', NULL);
INSERT INTO membership_assignment (assignment_id, membership_id, role_id, assigned_at, assigned_by_user_id, expires_at) VALUES ('90000000-0000-0000-0000-000000000003', '50000000-0000-0000-0000-000000000002', '40000000-0000-0000-0000-000000000005', '2026-01-06T09:05:00Z', '22222222-2222-2222-2222-222222222222', NULL);
INSERT INTO membership_assignment (assignment_id, membership_id, role_id, assigned_at, assigned_by_user_id, expires_at) VALUES ('90000000-0000-0000-0000-000000000004', '50000000-0000-0000-0000-000000000003', '40000000-0000-0000-0000-000000000004', '2026-01-08T09:05:00Z', '22222222-2222-2222-2222-222222222222', NULL);


INSERT INTO offering (offering_id, type, name, description, price_per_store, is_active) VALUES ('60000000-0000-0000-0000-000000000001', 'PLAN', 'Essentials', 'The base plan — everything a store needs to start selling', 50.00, TRUE);


INSERT INTO feature (feature_id, code, label, scope, description) VALUES ('70000000-0000-0000-0000-000000000001', 'multi_store', 'Multi-store', 'ORGANIZATION', 'Run more than one store under the organization');
INSERT INTO feature (feature_id, code, label, scope, description) VALUES ('70000000-0000-0000-0000-000000000002', 'cross_store_reports', 'Cross-store reports', 'ORGANIZATION', 'Reporting across every store in the organization');
INSERT INTO feature (feature_id, code, label, scope, description) VALUES ('70000000-0000-0000-0000-000000000003', 'store_reports', 'Store reports', 'STORE', 'Sales and inventory reports for a single store');
INSERT INTO feature (feature_id, code, label, scope, description) VALUES ('70000000-0000-0000-0000-000000000004', 'returns', 'Returns', 'STORE', 'Process customer returns and refunds');


INSERT INTO offering_feature (offering_id, feature_id) VALUES ('60000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000001');
INSERT INTO offering_feature (offering_id, feature_id) VALUES ('60000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000002');
INSERT INTO offering_feature (offering_id, feature_id) VALUES ('60000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000003');
INSERT INTO offering_feature (offering_id, feature_id) VALUES ('60000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000004');


INSERT INTO subscription (subscription_id, organization_id, offering_id, status, trial_ends_at, current_period_end, created_at, ended_at) VALUES ('80000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', '60000000-0000-0000-0000-000000000001', 'ACTIVE', NULL, '2026-08-01T00:00:00Z', '2026-01-01T00:00:00Z', NULL);


-- sales_order: completed sales rung up at Downtown (the receipts the Receipts tab lists). Mirrors
-- src/__mocks__/orders.json in gekkosuite-ui so the demo-mode UI and this seed data agree.
INSERT INTO sales_order (order_id, store_id, organization_id, order_number, store_customer_id, sold_by_user_id, status, payment_method, subtotal, discount_total, tax_total, total, created_at) VALUES ('d0000000-0000-0000-0000-000000000001', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', '1042', 'b0000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000003', 'COMPLETED', 'CARD', 36.50, 0, 2.92, 39.42, '2026-07-26T14:32:00Z');
INSERT INTO sales_order (order_id, store_id, organization_id, order_number, store_customer_id, sold_by_user_id, status, payment_method, subtotal, discount_total, tax_total, total, created_at) VALUES ('d0000000-0000-0000-0000-000000000002', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', '1041', 'b0000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000003', 'COMPLETED', 'CASH', 22.00, 0, 1.76, 23.76, '2026-07-25T11:18:00Z');
INSERT INTO sales_order (order_id, store_id, organization_id, order_number, store_customer_id, sold_by_user_id, status, payment_method, subtotal, discount_total, tax_total, total, created_at) VALUES ('d0000000-0000-0000-0000-000000000003', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', '1040', NULL, '10000000-0000-0000-0000-000000000003', 'COMPLETED', 'CARD', 22.00, 0, 1.76, 23.76, '2026-07-24T09:55:00Z');
INSERT INTO sales_order (order_id, store_id, organization_id, order_number, store_customer_id, sold_by_user_id, status, payment_method, subtotal, discount_total, tax_total, total, created_at) VALUES ('d0000000-0000-0000-0000-000000000004', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', '1039', 'b0000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000003', 'COMPLETED', 'CARD', 59.99, 0, 4.80, 64.79, '2026-07-21T16:04:00Z');
INSERT INTO sales_order (order_id, store_id, organization_id, order_number, store_customer_id, sold_by_user_id, status, payment_method, subtotal, discount_total, tax_total, total, created_at) VALUES ('d0000000-0000-0000-0000-000000000005', '20000000-0000-0000-0000-000000000001', '11111111-1111-1111-1111-111111111111', '1038', 'b0000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000003', 'COMPLETED', 'CASH', 42.75, 0, 3.42, 46.17, '2026-07-19T10:47:00Z');


-- sales_order_product: line items for each receipt above.
INSERT INTO sales_order_product (order_id, store_product_id, quantity, unit_price) VALUES ('d0000000-0000-0000-0000-000000000001', 'a0000000-0000-0000-0000-000000000001', 1, 24.00);
INSERT INTO sales_order_product (order_id, store_product_id, quantity, unit_price) VALUES ('d0000000-0000-0000-0000-000000000001', 'a0000000-0000-0000-0000-000000000002', 1, 12.50);
INSERT INTO sales_order_product (order_id, store_product_id, quantity, unit_price) VALUES ('d0000000-0000-0000-0000-000000000002', 'a0000000-0000-0000-0000-000000000008', 1, 22.00);
INSERT INTO sales_order_product (order_id, store_product_id, quantity, unit_price) VALUES ('d0000000-0000-0000-0000-000000000003', 'a0000000-0000-0000-0000-000000000006', 4, 3.25);
INSERT INTO sales_order_product (order_id, store_product_id, quantity, unit_price) VALUES ('d0000000-0000-0000-0000-000000000003', 'a0000000-0000-0000-0000-000000000007', 2, 4.50);
INSERT INTO sales_order_product (order_id, store_product_id, quantity, unit_price) VALUES ('d0000000-0000-0000-0000-000000000004', 'a0000000-0000-0000-0000-000000000010', 1, 59.99);
INSERT INTO sales_order_product (order_id, store_product_id, quantity, unit_price) VALUES ('d0000000-0000-0000-0000-000000000005', 'a0000000-0000-0000-0000-000000000009', 5, 3.75);
INSERT INTO sales_order_product (order_id, store_product_id, quantity, unit_price) VALUES ('d0000000-0000-0000-0000-000000000005', 'a0000000-0000-0000-0000-000000000001', 1, 24.00);

-- 1_0_26 shipments: recording shipments (carrier, tracking, photos) on dealer orders, docs/shipments.md.
INSERT INTO permission (permission_id, resource, action, description, is_elevated) VALUES ('30000000-0000-0000-0000-000000000041', 'dealer_order', 'ship', 'Record shipments (tracking numbers and photos) on dealer orders', FALSE);
INSERT INTO role_permission (role_id, permission_id) VALUES ('40000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000041');
