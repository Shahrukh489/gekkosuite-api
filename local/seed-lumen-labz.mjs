// Sets up Lumen Labz as its own organization and imports its inventory: locally, and for production (see
// handouts/src/azure-guide.html, "Migrations and seed data").
//
//   node local/seed-lumen-labz.mjs <path to lumen-inventory.csv> > lumen.sql
//   docker exec -i local-db-1 psql -U postgres -d gekkosuite -v ON_ERROR_STOP=1 --single-transaction < lumen.sql
//
// For production, set the real admin email and staff app address first (bash):
//   LUMEN_ADMIN_EMAIL=owner@lumenlabz.com STAFF_APP_URL=https://app.yourdomain.com node local/seed-lumen-labz.mjs ...
//
// Creates (or, on a re-run, leaves alone) the "Lumen Labz" organization, its "Lumen Labz Warehouse" store, an
// Org Admin login admin@lumenlabz.test and an Essentials subscription. Each run issues the admin a fresh
// 48-hour set-password link for the staff app (printed to stderr) — the password column holds an unusable
// placeholder until it's used.
//
// Products: one store_product per CSV row (stock_code, name, description, on_hand, cost). The CSV has no
// names, so the stock code is the name until someone types a real one in the staff app. A re-run updates
// stock and cost by stock code and adds new codes; it never deletes.
//
// Price: the store price is 0 — Lumen Labz has no list price, dealers buy at their tier's price (cost +
// markup, or the tier's override; 1_0_15.sql). A dealer with no tier, and any $0-cost item without an
// override, sees nothing to order. The CSV holds real cost prices: don't commit it.

import { randomBytes, createHash } from "node:crypto";
import { readFileSync } from "node:fs";

const csvPath = process.argv[2];
if (!csvPath) {
  console.error("Usage: node local/seed-lumen-labz.mjs <path to lumen-inventory.csv>");
  process.exit(1);
}

const ORG_ID = "a1000000-0000-0000-0000-000000000001";
const STORE_ID = "a1000000-0000-0000-0000-000000000002";
const ADMIN_USER_ID = "a1000000-0000-0000-0000-000000000003";
const ADMIN_MEMBERSHIP_ID = "a1000000-0000-0000-0000-000000000004";
const ADMIN_ASSIGNMENT_ID = "a1000000-0000-0000-0000-000000000005";
const SUBSCRIPTION_ID = "a1000000-0000-0000-0000-000000000006";
const ORG_ADMIN_ROLE_ID = "40000000-0000-0000-0000-000000000003";
const ESSENTIALS_OFFERING_ID = "60000000-0000-0000-0000-000000000001";
const ADMIN_EMAIL = process.env.LUMEN_ADMIN_EMAIL || "admin@lumenlabz.test";
const STAFF_APP_URL = (process.env.STAFF_APP_URL || "http://localhost:5173").replace(/\/+$/, "");

function sqlText(value) {
  return value === null || value === undefined || value === "" ? "NULL" : `'${String(value).replace(/'/g, "''")}'`;
}

function parseCsv(text) {
  const [header, ...lines] = text.trim().split(/\r?\n/);
  const columns = header.split(",");
  return lines.map((line) => {
    // The transcription has no quoted fields; a comma inside a value would shift columns, so refuse it.
    const values = line.split(",");
    if (values.length !== columns.length) {
      throw new Error(`Unexpected column count in: ${line}`);
    }
    return Object.fromEntries(columns.map((column, index) => [column, values[index].trim()]));
  });
}

const rows = parseCsv(readFileSync(csvPath, "utf8"));
const products = rows.map((row) => {
  const onHand = Number.parseInt(row.on_hand, 10);
  const cost = Number.parseFloat(row.cost);
  if (!row.stock_code || !Number.isFinite(onHand) || !Number.isFinite(cost) || cost < 0) {
    throw new Error(`Bad row: ${JSON.stringify(row)}`);
  }
  return { sku: row.stock_code, name: row.name || row.stock_code, description: row.description || null, stock: onHand, cost };
});

const setupSecret = randomBytes(32).toString("base64url");
const setupHash = createHash("sha256").update(setupSecret, "utf8").digest("hex");

const productValues = products
  .map((p) => `(${sqlText(p.sku)}, ${sqlText(p.name)}, ${sqlText(p.description)}, ${p.stock}, ${p.cost.toFixed(2)})`)
  .join(",\n    ");

const sql = `
INSERT INTO organization (organization_id, name, description, billing_status, created_at, updated_at, is_deleted)
VALUES ('${ORG_ID}', 'Lumen Labz', 'Local dev: Lumen Labz supplier org', 'ACTIVE', now(), now(), FALSE)
ON CONFLICT (organization_id) DO NOTHING;

INSERT INTO store (store_id, organization_id, name, type, description, country, currency, is_default, created_at, updated_at, is_deleted)
VALUES ('${STORE_ID}', '${ORG_ID}', 'Lumen Labz Warehouse', 'PHYSICAL', 'Imported from the Lumen Labz inventory', 'US', 'USD', TRUE, now(), now(), FALSE)
ON CONFLICT (store_id) DO NOTHING;

-- '!' can never verify (PasswordHasher expects salt:hash), so the only way in is the set-password link.
INSERT INTO user_account (user_id, organization_id, email, password, first_name, last_name, is_active, is_org_owner, created_at, updated_at, is_deleted)
VALUES ('${ADMIN_USER_ID}', '${ORG_ID}', '${ADMIN_EMAIL}', '!', 'Lumen', 'Admin', TRUE, TRUE, now(), now(), FALSE)
ON CONFLICT (user_id) DO NOTHING;

INSERT INTO membership (membership_id, user_id, scope, organization_id, store_id, is_active, created_at, updated_at, is_deleted)
VALUES ('${ADMIN_MEMBERSHIP_ID}', '${ADMIN_USER_ID}', 'ORGANIZATION', '${ORG_ID}', NULL, TRUE, now(), now(), FALSE)
ON CONFLICT (membership_id) DO NOTHING;

INSERT INTO membership_assignment (assignment_id, membership_id, role_id, assigned_at, assigned_by_user_id, expires_at)
-- Bootstrapped: there is no earlier admin to have assigned it, so it records itself.
VALUES ('${ADMIN_ASSIGNMENT_ID}', '${ADMIN_MEMBERSHIP_ID}', '${ORG_ADMIN_ROLE_ID}', now(), '${ADMIN_USER_ID}', NULL)
ON CONFLICT (assignment_id) DO NOTHING;

INSERT INTO subscription (subscription_id, organization_id, offering_id, status, trial_ends_at, current_period_end, created_at, ended_at)
VALUES ('${SUBSCRIPTION_ID}', '${ORG_ID}', '${ESSENTIALS_OFFERING_ID}', 'ACTIVE', NULL, now() + interval '1 year', now(), NULL)
ON CONFLICT (subscription_id) DO NOTHING;

-- A fresh link replaces any unused older one.
UPDATE account_setup_token SET used_at = now() WHERE user_id = '${ADMIN_USER_ID}' AND used_at IS NULL;
INSERT INTO account_setup_token (token_hash, purpose, organization_id, user_id, created_at, expires_at)
VALUES ('${setupHash}', 'STAFF_INVITE', '${ORG_ID}', '${ADMIN_USER_ID}', now(), now() + interval '48 hours');

WITH incoming (sku, name, description, stock, cost) AS (VALUES
    ${productValues}
),
updated AS (
    UPDATE store_product sp
    SET stock = i.stock, cost = i.cost, updated_at = now()
    FROM incoming i
    WHERE sp.store_id = '${STORE_ID}' AND sp.sku = i.sku AND NOT sp.is_deleted
    RETURNING sp.sku
)
INSERT INTO store_product (store_product_id, store_id, organization_id, name, description, sku, price, cost, stock, track_inventory, is_taxable, tax_rate, is_active, created_at, updated_at, is_deleted)
SELECT gen_random_uuid(), '${STORE_ID}', '${ORG_ID}', i.name, i.description, i.sku, 0, i.cost, i.stock, TRUE, TRUE, 0, TRUE, now(), now(), FALSE
FROM incoming i
WHERE i.sku NOT IN (SELECT sku FROM updated)
  AND NOT EXISTS (SELECT 1 FROM store_product sp WHERE sp.store_id = '${STORE_ID}' AND sp.sku = i.sku AND NOT sp.is_deleted);
`;

process.stdout.write(sql);
console.error(`${products.length} products. Admin login: ${ADMIN_EMAIL}`);
console.error(`Set the admin's password (valid 48h): ${STAFF_APP_URL}/set-password?token=${setupSecret}`);
