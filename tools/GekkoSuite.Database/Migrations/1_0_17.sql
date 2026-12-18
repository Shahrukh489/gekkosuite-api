-- ============================================================================
-- V1.0.17 — organization logo (docs/branding.md).
--
-- One logo per organization, shown in the staff app's sidebar and the dealer
-- portal. Kept in its own table, not a column on organization, so the many reads
-- of organization never drag image bytes along.
--
-- The API stores only what it re-encoded itself (BrandingService): a PNG at most
-- 512 px on its longest side. The original upload is never kept, so nothing a
-- user sent (metadata, a disguised file) is ever served back.
-- ============================================================================

CREATE TABLE organization_logo (
    organization_id    UUID PRIMARY KEY REFERENCES organization (organization_id),
    -- the re-encoded image
    image              BYTEA NOT NULL,
    -- always image/png today; stored so the serving endpoint never has to guess
    content_type       TEXT NOT NULL,
    width              INTEGER NOT NULL,
    height             INTEGER NOT NULL,
    -- also the logo's version: clients load /branding/{org}/logo?v=<this>, so a new upload changes the URL
    updated_at         TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_by_user_id UUID REFERENCES user_account (user_id),
    CONSTRAINT organization_logo_content_type CHECK (content_type IN ('image/png')),
    CONSTRAINT organization_logo_size CHECK (width BETWEEN 1 AND 512 AND height BETWEEN 1 AND 512),
    -- well under this after re-encoding; a backstop against a bug storing the raw upload
    CONSTRAINT organization_logo_bytes CHECK (octet_length(image) <= 1048576)
);
