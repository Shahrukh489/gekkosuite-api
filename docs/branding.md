# Branding: organization logo

Each organization can upload **one logo**. It replaces the GekkoSuite mark in the staff app's sidebar and
in its dealer portal (header after sign-in, and the "Choose a supplier" list for a dealer who buys from
several organizations). Built 2026-12-13; nothing else (colours, fonts) is brandable — "simple over
flexible" (`docs/overview.md`).

| Piece | Where |
|---|---|
| Table `organization_logo` (one row per org: PNG bytes, size, `updated_at`) | `1_0_17.sql` |
| Permission `organization:edit` (`30000000-…-038`, elevated, Org Admin) | `local/mock_data.sql` |
| `PUT` / `DELETE /organization/logo`, public `GET /branding/{organizationId}/logo` | `BrandingController`, `BrandingService`, `BrandingRepository` |
| `logoPath` on `GET /organization`; `organizationLogoPath` on `GET /dealer/me` and on the login org choices | `OrganizationDto`, `DealerSessionDto`, `DealerOrganizationChoiceDto` |
| Staff **Branding** screen (`/organization/branding`) and sidebar logo | `gekkosuite-ui/src/pages/organization/branding/`, `base-layout.tsx` |
| Portal header and supplier picker | `gekkosuite-dealer-portal/src/components/portal-layout.tsx`, `pages/login.tsx` |


## Why the database, not object storage

One small image per org (re-encoded, typically 10–60 KB) is nothing for Postgres, and keeping it there
means no new service, bucket or secret, and it is backed up and tenant-stamped like everything else. Move
logos to object storage (S3 / Azure Blob / R2) when something heavier arrives — **product images** would be
the trigger — and keep `logoPath` as the contract so the apps don't change.


## Upload rules (and why each exists)

Uploaded files are an attack surface, so `BrandingService` never stores or serves what the user sent:

1. **≤ 2 MB** request body (checked by Kestrel, the controller and the service).
2. **PNG, JPEG or WebP only**, decided from the file's *contents* (Skia's decoder), not its name or
   `Content-Type`. **No SVG** — an SVG can carry script. No GIF.
3. **Dimensions checked before decoding** (≤ 6000 px a side, ≤ 16 MP), so a tiny file claiming huge
   dimensions can't make the API allocate gigabytes (a "decompression bomb").
4. **Decoded, shrunk to fit 512 × 512, re-encoded as PNG.** Only that copy is stored: no EXIF/metadata,
   nothing a crafted file could smuggle through. The table's `CHECK`s back this up (PNG only, ≤ 512 px,
   ≤ 1 MB).

Image work uses **SkiaSharp** (MIT). Linux hosts need its native library, which the
`SkiaSharp.NativeAssets.Linux.NoDependencies` package ships — keep it when deploying to a Linux container.


## Transparent backgrounds

Added 2026-12-16 because most clients upload a logo on a white box (every JPEG has one), which shows as a
white rectangle in the dealer portal header and the staff sidebar instead of blending in. On upload,
`LogoBackground` (called from `BrandingService.ReencodeLogo`) makes such a logo transparent:

| Step | What happens | Why |
|---|---|---|
| Detect | At least 85% of the image's edge pixels must be one opaque, **light** colour (each channel ≥ 200) | A dark or coloured surround is usually a badge-style logo, not a background: left alone. An already transparent logo is left alone |
| Remove | Flood fill **from the edges** through that colour only; pure background becomes transparent | White *inside* the logo (a white figure, the inside of an "o" that the fill can't reach) is kept |
| Soften | Pixels partly logo, partly background (anti-aliased edges) are made partly transparent and their true colour recovered | No white fringe or jagged edges on dark backgrounds |
| Trim | Fully transparent margins are cropped (2 px kept) | The logo lines up in the header instead of floating in empty space |

Staff can turn removal off with the **Remove white background** checkbox on the Branding page (form field
`removeBackground=false`), for a logo whose white box is part of its design. The response's `backgroundRemoved`
says whether anything was removed. An image that's almost entirely white is stored as uploaded rather than as
nothing. Limit: white enclosed inside the logo stays white, so a logo with white letter-holes still shows them
on a dark page. The staff sidebar's dark mode keeps a small white chip behind the logo for that reason.

## Light and dark logos

Added 2026-12-16 (`1_0_24.sql`): `organization_logo` holds up to two logos per org, keyed by `variant`.

| Variant | What it's for | Where it shows | Background removed on upload |
|---|---|---|---|
| `LIGHT` (the main logo) | Light backgrounds | Everywhere: dealer portal, invoices, emails, staff app in light mode, and in dark mode when there's no `DARK` one (on a white chip) | A white / off-white box |
| `DARK` (optional) | Dark backgrounds, e.g. a white-text version | Staff app in dark mode, with no chip | A black / near-black box |

The endpoints take `?variant=dark` (default `light`): `PUT`/`DELETE /organization/logo` and the public
`GET /branding/{organizationId}/logo`. `OrganizationDto` carries `logoPath` and `darkLogoPath`. Removing the dark
logo falls back to the main one. Invoices always print the main logo (they're on white), and the dealer portal
has no dark mode yet, so it uses the main logo too.

**Deploying:** `1_0_24` changes the table's key, and the previous API build's upload query no longer matches it.
Run the migration and deploy the new API together. In the gap, logo uploads fail with a 500. This happened
locally on 2026-12-16.

## Serving it publicly

`GET /branding/{organizationId}/logo` is `[AllowAnonymous]`: an `<img>` can't send a bearer token, the
portal shows the logo before sign-in (supplier picker), and emails will need it too. The org id (a UUID) is
the only key; the endpoint reads nothing but the logo table and 404s for an org without one (or deleted).
A logo is something a business shows its customers anyway, so it isn't treated as secret.

- The API hands out a **versioned path**, `/branding/{id}/logo?v=<upload time in ms>`. A new upload is a new
  URL, so versioned requests are cached for a year (`immutable`); unversioned ones for 5 minutes.
- Responses carry `X-Content-Type-Options: nosniff` and `Content-Security-Policy: default-src 'none';
  sandbox`, so the bytes are only ever treated as an image.
- Clients build the full URL from their own API base (`apiAssetUrl` in each app).


## Not done yet

- **Store users** (cashiers, store managers) still see the GekkoSuite mark: only ORGANIZATION users load
  the organization record. Adding `logoPath` to the profile (`/auth/me`) would cover them.
- **Invite emails** don't show the logo. They'd need the API's public URL in config (e.g.
  `Email:ApiPublicUrl`) to build an absolute image link.
- Demo-mode mocks have no `logoPath`, so demo mode always shows the GekkoSuite mark.
