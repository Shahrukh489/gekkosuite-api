# Shipments: tracking and photos for dealer orders

Built 2026-12-16 (`1_0_26.sql`). Staff record each package or delivery sent for a dealer order; the dealer sees it on
the order in the portal and is emailed. Decisions (the user's): an order can have **several shipments** (split or
backordered deliveries), each with **up to 5 photos**, and the dealer is **emailed** when one is added. Pirate Ship
comes next, as an option (see the end).


## What staff do (staff app → **Shipping**)

| Screen | What's there |
|---|---|
| **To ship** tab | Confirmed dealer orders with nothing shipped yet, **oldest first**: the packing queue |
| **Shipped** / **All** tabs | Orders with shipments; every dealer order |
| Order page | **Shipments** (each: carrier, tracking number, Track link, ship date, note, photos) and **What to pack** (the lines, PO number, dealer's note). **Add shipment** opens a form: carrier, tracking number, ship date, note, and "Email the dealer" (on by default). Photos are added on the shipment afterwards (camera button, several at once). Edit corrects details without a second email; delete removes a shipment recorded by mistake, with its photos |

Only a **confirmed** order can be shipped (`sales_order.status = 'COMPLETED'`): not one awaiting credit approval or
card payment, and not a cancelled one. Everything needs the new permission **`dealer_order:ship`** (`-041`, granted
to Org Admin in `local/mock_data.sql`; add it to the real seed).


## What the dealer sees (portal)

- On the order: a **Shipment(s)** section with each package's carrier, tracking number (tap to copy), **Track with
  UPS/USPS/FedEx/DHL** (the carrier's own tracking page), ship date, note and photos (tap to enlarge).
- On the order list: a **Shipped** badge.
- An email "Order 1061 from Dev Org has shipped" with the tracking number, a Track button and a link to the order.
  It goes to the contact who placed the order. It isn't resent when a shipment is edited.


## How it's built

| Piece | Detail |
|---|---|
| `shipment` | carrier (`USPS`/`UPS`/`FEDEX`/`DHL`/`OTHER`), tracking number (required except for OTHER), ship date, note, who recorded it. A trigger keeps it to dealer-portal orders of the same org |
| `shipment_photo` | JPEG bytes, ≤ 1600 px, ≤ 2 MB (a backstop: they're a few hundred KB). Same-org trigger; deleted with the shipment |
| Photo processing (`ShipmentPhotoProcessor`) | JPEG, PNG or WebP up to 15 MB. Decoded scaled-down where the format allows (a 48 MP phone photo doesn't need 190 MB), **turned upright** from the camera's orientation tag (phones save photos sideways), shrunk to 1600 px, re-encoded as JPEG on white (no transparency, no location or camera metadata) |
| Photo addresses | `/shipment-photos/{org}/{photo}?exp=…&sig=…`, anonymous (an `<img>` can't send a token) but **signed** with a key derived from the JWT secret over org, photo and expiry, valid ~6 hours (rounded to the hour so a page's photos keep one address and cache). A wrong, altered or expired signature is a 404 |
| Tracking links | Built from the carrier: USPS, UPS, FedEx, DHL public tracking pages; none for OTHER |
| Endpoints | `GET /organization/shipping?filter=to_ship|shipped|all`, `GET …/{orderId}`, `POST/PUT/DELETE …/{orderId}/shipments[/{id}]`, `POST/DELETE …/shipments/{id}/photos[/{photoId}]`. Dealer orders (`GET /dealer/orders/{id}`) carry `shipments`; the list carries `shipmentCount` |
| RLS | Both tables have the standard tenant policy (`1_0_20` pattern) |

Storing photos in the database is fine at this scale (like logos, `docs/branding.md`); move them to object storage
(Azure Blob) if volume grows.


## Not done yet

- **EasyPost (planned 2026-12-17, `docs/easypost.md`)**: buy labels on the order page from each client's own
  EasyPost account, with the shipment, dealer email and live tracking automatic. Proposed as the replacement for the
  Pirate Ship spreadsheet plan below; the user hasn't decided yet.
- **Pirate Ship (next, optional per org).** Pirate Ship has **no public API** (their support article says so), so the
  integration is spreadsheets: export orders to ship in Pirate Ship's upload format (addresses, weights) to buy
  labels in bulk, then import Pirate Ship's tracking export to create shipments matched by order number (emailing
  dealers as usual). Shippo or ShipStation have real APIs if hands-off is ever wanted.
- ~~No shipping addresses yet~~: dealers have saved shipping addresses and orders a ship-to since `1_0_28`
  (`docs/easypost.md`). Invoices still print only the billing address.
- No live tracking status (in transit / delivered) in GekkoSuite: the Track button opens the carrier's page.
- Staff Receipts don't show shipments; the Shipping page is where they live.
