# Hosting cost estimate and usage tracking

An assessment, not a build plan: what this system would cost to run in the cloud, how that cost grows
over time, and what "tracking usage" means once multiple orgs are on it. Grounded against the real
schema (`local/schema_combined.sql`) and the current architecture (.NET API + Postgres, two React SPAs,
no cache or search layer today), not a generic cloud-pricing guess.


## Today's data footprint

2,000,000 rows across products and sales history sounds like a lot. It is not, for Postgres. Working
from the real column widths:

| Table | Est. size per row (data + indexes) | Why |
|---|---|---|
| `store_product` | ~400 bytes | 5 indexes: `store_id`, unique `sku`, unique `barcode`, `product_id`, `group_id` |
| `sales_order` | ~200 bytes | 2 indexes: `store_id`, unique `(store_id, order_number)` |
| `sales_order_product` | ~100 bytes | Composite PK only, no secondary indexes |

An illustrative 2,000,000-row split (200,000 products, 400,000 orders, 1,400,000 order lines, a
plausible shape for 50-100 stores over a couple of years) comes to roughly **285 MB** of actual
table+index data. Padding generously for WAL, autovacuum bloat, TOAST, and every smaller table (users,
customers, returns, purchase orders) still lands **well under 2 GB total**. The cheapest paid tier on
every managed Postgres provider starts at 10-20+ GB of storage, so this data volume alone never becomes
a line item worth optimizing.


## Hosting cost today

Two realistic paths, both assuming a single-company deployment (one org, 50-100 stores) rather than a
multi-tenant SaaS serving many separate customers at once.

**Cheap-and-boring path** (Render / Railway / Fly.io / DigitalOcean App Platform):

| Item | Estimate |
|---|---|
| Managed Postgres, smallest real tier (1-2 vCPU, 2-4 GB RAM, 25-40 GB storage) | $15-50/mo |
| API container, 1-2 small instances for basic redundancy | $30-50/mo |
| Two static SPA frontends (Vercel/Netlify/Cloudflare Pages free tier, or bundled) | $0-20/mo |
| Backups + bandwidth | $10-20/mo |
| **Total** | **~$75-150/mo** |

**Major cloud provider path** (AWS / Azure / GCP), more ops overhead, worth it for VPC isolation,
compliance tooling, or an existing ecosystem commitment:

| Item | Estimate |
|---|---|
| RDS/Azure Postgres, small instance, single-AZ | $50-90/mo |
| Same, Multi-AZ (recommended once real payments are flowing through it) | $100-180/mo |
| API hosting (Fargate / App Service / Container Apps), small + autoscale | $40-100/mo |
| Load balancer | $20/mo |
| Static hosting (S3+CloudFront / Static Web Apps) | $5-20/mo |
| Backups, monitoring/logging, egress | $20-40/mo |
| **Total** | **~$200-450/mo**, more with stricter HA/compliance requirements |

These are directional ranges, region- and provider-specific, and will drift with time. Not quotes.


## How cost grows with scale

The binding constraint moves as the deployment grows. It is not data volume for a long time, given how
small and well-indexed this schema's rows are.

| Stage | Trigger | What changes | Rough cost |
|---|---|---|---|
| 1. Launch | A handful of orgs, under 20 stores total | Single small Postgres, 1-2 small API instances, no HA, no cache, no replica. Comfortably past 2M rows here. | $75-150/mo |
| 2. Real revenue on the line | Any outage now means a live POS can't ring sales | Multi-AZ/HA for Postgres (roughly doubles that line item), a second API replica behind a load balancer for zero-downtime deploys | $150-250/mo (cheap path) or $300-450/mo (major cloud) |
| 3. Real multi-tenant growth | Dozens to hundreds of orgs, or one org past ~100-200 stores | Not storage, still under a few GB here. The real trigger is concurrent connections and query load: bump Postgres to a mid-tier (more vCPU/RAM/`max_connections`), add connection pooling (e.g. PgBouncer) if not already there, split heavy dashboard/report queries to a read replica | $300-600/mo |
| 4. Large scale | Report queries over years of `sales_order` history start slowing even with indexes; hot catalog reads show latency under load | Redis for hot reads (catalog, dashboard summaries), date-partition `sales_order`/`sales_order_product`, revisit sharding orgs across DB instances (rarely needed before very high transaction volume) | Low hundreds to low thousands/mo |

Two more factors sit outside the stage table because they are conditional, not scale-driven:

- **Full-catalog fuzzy search.** If a large catalog ever needs fast fuzzy/typo-tolerant search across
  the whole thing rather than store-scoped exact/prefix lookups, a Postgres trigram index is usually
  still enough at this scale. A dedicated search engine (Elasticsearch, Algolia) isn't warranted until
  much higher volume or genuinely global cross-store search.
- **Backup retention length and compliance scope.** PCI scope in particular, if card data ever touched
  this system directly, which it shouldn't: payment processing should stay off-system.


## Growth from sales-history retention alone

Adding orgs is one growth axis. A single business with a fixed store count also grows the database
every day it operates, since nothing here deletes or archives sales history. This is scalable for four
reasons:

- **Storage cost stays flat and cheap.** Even a decade of dense retention across 100 stores lands
  around 60 GB, a few dollars to $15-30/mo of incremental storage.
- **The real risk is query speed, not size or cost.** Reports and dashboards scanning wide date ranges
  are what slows down as a table grows into the tens of millions of rows, not the storage bill.
- **The fix is well-understood and non-disruptive.** Date-range partitioning and tiered retention are
  both additive; no application code has to change.
- **None of it needs to be built now.** Both mitigations are deferrable until a table actually crosses
  that row-count threshold.

The numbers behind that, using the same row-size math at realistic transaction volume:

| Scenario | Per store/year | 100 stores, 5 years | 100 stores, 10 years |
|---|---|---|---|
| Moderate (150 sales/day/store, ~3 lines each) | ~27.4 MB | ~14 GB | ~27 GB |
| Higher volume (300 sales/day/store, ~3.5 lines each) | ~60 MB | ~30 GB | ~60 GB (~110M orders, ~380M lines) |

The two mitigations, in more detail:

1. **Date-range partitioning** (monthly or yearly) on `sales_order`/`sales_order_product`. Postgres
   handles this natively: a query scoped to a recent date range only touches recent partitions. No
   application code needs to change, since the table still looks like one table to every query.
2. **Tiered retention.** Most day-to-day reporting cares about recent trends, not a specific sale from
   years ago. If the business needs years of retention for tax or audit purposes but not low-latency
   access to it, older partitions can move to cheap cold storage (or a separate analytics warehouse)
   while the live OLTP database stays small and fast indefinitely.

Neither is needed at today's scale. Build them when a table actually crosses tens of millions of rows,
not before.


## Tracking usage across multiple orgs

"Usage" splits into three different things once more than one org is on the system. Only one of them
already exists.

### 1. Billing usage, by store count

Already built. `docs/plans.md`'s subscription model bills **per store**, not per API call or byte
stored:

```
billed quantity = COUNT(*) FROM store WHERE organization_id = ? AND is_deleted = false
```

Every `ACTIVE` subscription's Stripe quantity is kept in sync with that count, with a nightly
reconciliation job as the safety net for drift (`docs/plans.md`, "Billing & store count"). Per-org
billing usage is precise and already designed. This one is solved.

### 2. Product and activity usage

Queryable today, not surfaced anywhere yet. Every tenant-scoped table already carries
`organization_id` (`sales_order`, `store_product`, `store_customer`, and so on), so "how much is org X
actually doing" (sales volume, transaction count, active stores, catalog size) is a plain
`WHERE organization_id = ?` query today. Nothing stops an internal admin dashboard from being built on
top of this; it just doesn't exist as a page anywhere yet.

### 3. Infrastructure resource usage

Doesn't exist. This is a **shared multi-tenant database**: one Postgres instance, tenant isolation via
`organization_id` + RLS, not one database per org. That architecture makes fine-grained infra cost
attribution inherently approximate. Postgres doesn't hand this out for free:

- **Storage per org**: no built-in metric. Would need a periodic job that counts rows per org across
  every tenant-scoped table and multiplies by average row size (the same math used above), an
  approximation refreshed on a schedule, not a live number.
- **API request volume per org**: nothing logs this today, though the natural hook already exists.
  `AuthenticationMiddleware` resolves `organizationId` from the JWT on every request (that's what
  stamps RLS). That's exactly where a per-org counter or a structured log line would go.
- **Compute time per org**: the hardest of the three. One shared API process serves every org, so
  there's no natural per-tenant CPU boundary. This realistically needs an APM tool (Application
  Insights, Datadog) with `organization_id` tagged onto each request trace/span, not something to build
  from scratch.

If "usage" means what gets billed, that's already solved (store count). If it means which org is
costing the most in infrastructure, that doesn't exist yet. The cheapest first step is the
request-counter at the auth-middleware layer, since that hook already exists.


## Customer pricing plan

`docs/plans.md` already computes the billed quantity as an org's active store count and syncs it to a
Stripe subscription item. A volume-tiered price per store is a **Stripe graduated-pricing configuration
on that same item**, not new billing logic. "Stripe owns the money, we own the count" still holds.

The tier bands below track the cost-per-store curve from the scaling table above. Infra is shared
across every org (one RLS-isolated database, not one deployment per customer), so the actual cost of
serving one more store keeps shrinking as volume grows. The lower per-store rate at higher tiers passes
some of that saving back, rather than just expanding margin indefinitely.

| Tier | Store count | Price/store/mo | Why this band |
|---|---|---|---|
| Starter | 1-5 | $50 | `docs/plans.md`'s existing Basic price. Breaks even on Stage 1 infra ($75-150/mo total) at 2-3 stores |
| Growth | 6-20 | $45 | First volume discount. Still healthy margin, encourages growing past a single-store trial |
| Business | 21-50 | $40 | Roughly where Stage 2 HA infra becomes worth turning on; the rate still expands margin while funding it |
| Scale | 51-150 | $35 | Roughly where Stage 3 infra (pooling, read replica) gets triggered |
| Enterprise | 150+ | Custom | At this volume, dedicated support/SLAs and per-customer negotiation fit better than a fixed public rate |

Notes:

- **Add-ons** (e.g. the Marketing add-on in `docs/plans.md`'s example) can stay flat-priced per store
  regardless of tier. Simpler, and add-ons are optional revenue rather than the base cost floor. They
  could follow the same tiering later if wanted.
- **Annual billing discount** (commonly ~15-20% off monthly) is a separate lever, worth adding once
  churn data exists to justify it. Not designed here.
- These price points are a starting proposal grounded in the infra cost-per-store curve, not a market
  study. Actual pricing should ultimately be value-based (what running the POS is worth to the
  customer), with this table serving as the margin floor to check against, not the pricing method
  itself.


## Open questions

1. **Single-company deployment, or multi-tenant SaaS serving many separate customers?** The cost
   estimate above assumes the former (`CLAUDE.md`: "a multi-store POS system for a single company"). A
   true multi-tenant SaaS model changes both the cost math (shared compute amortized across tenants)
   and makes infra-usage tracking (see above) a real near-term need rather than a nice-to-have.
2. **What's the actual expected concurrent transaction volume?** Not answered here. This is the number
   that would move the compute estimate the most, more than any data-volume figure.
3. **Is Multi-AZ/HA a requirement from day one**, or acceptable to add once real payment volume
   justifies it? Roughly doubles the database cost line either way.
