-- ============================================================================
-- V1.0.15 — dealer price tiers (docs/dealer-portal.md, "Price tiers").
--
-- An org defines named tiers (Gold, Silver, ...). Each tier prices a product at
-- its cost plus the tier's markup, unless the tier has an override price for that
-- product. Staff put each dealer on one tier (or none: a dealer with no tier pays
-- the store's own price, as before). Overrides are per store_product, because
-- price and cost are per store (CLAUDE.md: stock and price always stay per-store).
--
-- Resolution, used by the dealer catalog and dealer orders alike:
--   1. the tier's override for the product, if any;
--   2. else cost x (1 + markup_percent / 100), rounded to cents, if cost > 0;
--   3. else the store's own price.
-- ============================================================================

CREATE TABLE price_tier (
    price_tier_id   UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    organization_id UUID NOT NULL REFERENCES organization (organization_id),
    name            TEXT NOT NULL,
    -- 25 = cost + 25%
    markup_percent  NUMERIC(6,2) NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    is_deleted      BOOLEAN NOT NULL DEFAULT FALSE,
    deleted_at      TIMESTAMPTZ,
    CONSTRAINT price_tier_markup_not_negative CHECK (markup_percent >= 0),
    CONSTRAINT price_tier_name_not_blank CHECK (length(trim(name)) > 0)
);

CREATE UNIQUE INDEX price_tier_name_per_org ON price_tier (organization_id, lower(name)) WHERE NOT is_deleted;

CREATE TABLE price_tier_product (
    price_tier_id    UUID NOT NULL REFERENCES price_tier (price_tier_id),
    store_product_id UUID NOT NULL REFERENCES store_product (store_product_id),
    -- the tier's price for this product, replacing the cost + markup rule
    price            NUMERIC(12,2) NOT NULL,
    updated_at       TIMESTAMPTZ NOT NULL DEFAULT now(),
    PRIMARY KEY (price_tier_id, store_product_id),
    CONSTRAINT price_tier_product_price_not_negative CHECK (price >= 0)
);

-- NULL = no tier: the dealer pays the store's own price.
ALTER TABLE customer ADD COLUMN price_tier_id UUID REFERENCES price_tier (price_tier_id);

-- A tier only ever prices its own org's products and dealers. The service checks this first with a
-- clear error; these triggers are the backstop (CLAUDE.md, defense-in-depth).
CREATE FUNCTION price_tier_product_check_org() RETURNS trigger AS $$
BEGIN
    IF (SELECT organization_id FROM price_tier WHERE price_tier_id = NEW.price_tier_id)
       IS DISTINCT FROM (SELECT organization_id FROM store_product WHERE store_product_id = NEW.store_product_id) THEN
        RAISE EXCEPTION 'price_tier_product: tier and product belong to different organizations';
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER price_tier_product_check_org
    BEFORE INSERT OR UPDATE ON price_tier_product
    FOR EACH ROW EXECUTE FUNCTION price_tier_product_check_org();

CREATE FUNCTION customer_price_tier_check_org() RETURNS trigger AS $$
BEGIN
    IF NEW.price_tier_id IS NOT NULL
       AND (SELECT organization_id FROM price_tier WHERE price_tier_id = NEW.price_tier_id) IS DISTINCT FROM NEW.organization_id THEN
        RAISE EXCEPTION 'customer: price tier belongs to a different organization';
    END IF;
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER customer_price_tier_check_org
    BEFORE INSERT OR UPDATE OF price_tier_id, organization_id ON customer
    FOR EACH ROW EXECUTE FUNCTION customer_price_tier_check_org();
