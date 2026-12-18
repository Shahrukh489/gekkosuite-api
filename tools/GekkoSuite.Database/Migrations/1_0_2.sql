-- 1_0_2: superseded, kept so the version sequence has no gap.
--
-- This used to create the `offering` type and table and seed a "Pro" plan and "Marketing" add-on. 1_0_0.sql was
-- later rewritten to create `offering`, `feature` and `offering_feature` itself, so on an empty database this
-- script failed ("type offering_type already exists"), and its catalog no longer matched the one the app and
-- local/seed-lumen-labz.mjs use (the "Essentials" plan). The real catalog is seeded in 1_0_31.sql. Found by
-- rehearsing every migration on an empty database before the first production deploy (2026-12-17).
SELECT 1;
