// Creates a platform-console admin (docs/platform-console.md), or issues an existing one a fresh link. Prints SQL to
// stdout and the one-time set-password link to stderr, so the SQL can be piped straight into psql:
//
//   node local/new-platform-admin.mjs <email> "<name>" | docker exec -i local-db-1 psql -U postgres -d gekkosuite -v ON_ERROR_STOP=1 --single-transaction -q
//
// For production, set the staff app address first (deploy/8-platform-admin.ps1 does all of this):
//   STAFF_APP_URL=https://app.yourdomain.com node local/new-platform-admin.mjs ...
//
// The password column holds '!' (never verifies) until the link is used. Re-running for the same email keeps the
// current password working and only replaces the link; using the new link sets a new password (a recovery path).
// The link works for 24 hours, once.

import { randomBytes, createHash, randomUUID } from "node:crypto";

const [email, name] = process.argv.slice(2);
if (!email || !name) {
  console.error('Usage: node local/new-platform-admin.mjs <email> "<name>"');
  process.exit(1);
}

const normalizedEmail = email.trim().toLowerCase();
if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(normalizedEmail) || normalizedEmail.length > 254) {
  console.error(`Not a valid email: ${email}`);
  process.exit(1);
}

if (name.trim().length === 0 || name.trim().length > 128) {
  console.error("The name must be 1–128 characters.");
  process.exit(1);
}

const STAFF_APP_URL = (process.env.STAFF_APP_URL || "http://localhost:5173").replace(/\/+$/, "");

function sqlText(value) {
  return `'${String(value).replace(/'/g, "''")}'`;
}

// 256 bits, URL-safe, like the API's own links; only the SHA-256 is stored.
const secret = randomBytes(32).toString("base64url");
const secretHash = createHash("sha256").update(secret, "utf8").digest("hex");

process.stdout.write(`
INSERT INTO platform_admin (platform_admin_id, email, name, password_hash, is_active, setup_token_hash, setup_token_expires_at, created_at, updated_at)
VALUES ('${randomUUID()}', ${sqlText(normalizedEmail)}, ${sqlText(name.trim())}, '!', TRUE, '${secretHash}', now() + interval '24 hours', now(), now())
ON CONFLICT (email) DO UPDATE
SET setup_token_hash = EXCLUDED.setup_token_hash,
    setup_token_expires_at = EXCLUDED.setup_token_expires_at,
    is_active = TRUE,
    updated_at = now();
`);

console.error("");
console.error(`Set the platform admin's password (works once, for 24 hours):`);
console.error(`  ${STAFF_APP_URL}/platform/set-password?token=${encodeURIComponent(secret)}`);
console.error("");
