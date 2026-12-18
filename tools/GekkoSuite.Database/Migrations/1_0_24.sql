-- 1_0_24: a second logo for dark backgrounds (docs/branding.md, "Light and dark logos").
--
-- An organization keeps its main logo (LIGHT: made for light backgrounds, used everywhere as before: the dealer
-- portal, invoices, emails, the staff app in light mode) and may add a DARK one, shown on dark backgrounds
-- (the staff app in dark mode). With no DARK logo, dark backgrounds fall back to the main one.

ALTER TABLE organization_logo ADD COLUMN variant TEXT NOT NULL DEFAULT 'LIGHT';
ALTER TABLE organization_logo ADD CONSTRAINT organization_logo_variant CHECK (variant IN ('LIGHT', 'DARK'));

-- One logo per variant per org, instead of one per org.
ALTER TABLE organization_logo DROP CONSTRAINT organization_logo_pkey;
ALTER TABLE organization_logo ADD PRIMARY KEY (organization_id, variant);
