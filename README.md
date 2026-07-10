# Foodstore

Foodstore is a multi-tenant restaurant platform for operating a food business end to end: point of sale, kitchen production, public self-ordering, back-office administration, customer loyalty, content, payments, and financial reconciliation.

It is a monorepo with four applications and a .NET API, designed so a platform operator can onboard restaurant organizations, organizations can manage multiple branches, and branch-level operations stay isolated.

## What is implemented

| Area | Current capabilities |
| --- | --- |
| Organization & tenancy | Platform operators onboard organizations and create branches. Authorization and data access are scoped to the current organization and branch. |
| POS & kitchen | Staff create orders with menu items, combos, add-ons, discounts, customers, and payment methods. Kitchen screens receive real-time order updates and move orders through preparation. |
| Public ordering | Branch-specific kiosk and table-QR links expose a limited ordering context. Orders use entry tokens, idempotency keys, order-status tokens, fulfilment rules, and configurable payment choices. |
| Menu operations | Categories, menu items, add-ons, combos, order sources/tables, images, discounts, and payment settings are managed from the admin application. |
| Orders & payments | Orders support their lifecycle, history, split payments, payment intents, provider callbacks, refunds/adjustments, and real-time updates. |
| Finance | Organization accounts, branch wallets, double-entry journal views, CSV exports, controlled finance adjustments, and settlement batches are available. |
| Settlements | Authorized users can generate daily settlement batches, review provider fees/commissions/holds, transition the batch state, receive SignalR updates, and export CSV. |
| CRM | Customer profiles, loyalty points, membership data, QR identifiers, customer history, and leaderboards are supported. |
| CMS & media | Blog posts, blocks, categories, tags, SEO data, scheduling, revisions, settings, uploads, media-usage tracking, and unused-media cleanup are supported. |
| Analytics | Dashboard KPIs, sales reports, popular items, ML.NET sales forecasts, and order co-occurrence combo recommendations are included. |
| E-invoicing | Provider, invoice, dashboard, cancellation, and settings workflows are implemented behind a provider factory. Viettel and MISA adapters are currently test/stub integrations; production issuing requires provider credentials and real API/SDK integration. |

## Business flows

```text
Platform operator
  └─ onboards organization → creates branches → assigns memberships/roles

Branch staff
  └─ POS or public-ordering link → order → payment intent/counter payment
       → kitchen preparation → order completion → ledger/wallet entries
       → settlement generation → approval/payout reconciliation

Back office
  └─ manages menu, employees, customers, discounts, content, media, reports, and e-invoices
```

### Order lifecycle

The normal order states are `pending → confirmed → preparing → ready → served → paid`; an order may also be `cancelled`. The exact allowed transition is enforced by the backend state machine. Public digital-payment orders create a payment intent; provider callbacks are first accepted as durable webhook events and are then processed into payment/order state changes.

### Access model

- `root` is the platform operator with all permissions.
- `company_admin` is intended for an organization administrator; it has tenant-scoped business permissions but cannot perform platform/system administration.
- Other employee access is governed by permission claims such as `orders.view`, `finance.ledger.view`, and `settlement.approve`.
- The Next.js admin uses Better Auth with an HttpOnly session cookie. Browsers call the Next.js BFF proxy; they do not receive API access or refresh tokens.

## Architecture

```text
Browser
  ├─ SvelteKit store: POS, kitchen, public ordering
  ├─ Next.js admin: Better Auth BFF and management UI
  └─ Astro: landing site
             │
             ▼
ASP.NET Core API (.NET 10, REST + SignalR)
  ├─ Usecase: business rules, DTOs, interfaces, state machines
  ├─ Core: domain entities and constants
  └─ Infrastructure: EF Core, PostgreSQL, Redis, storage, payment adapters
             │
             ├─ PostgreSQL 18
             ├─ Redis 8
             └─ Azure Blob Storage (default) or RustFS/S3
```

The API follows Clean Architecture. Dependencies point inward: `Web → Usecase → Core`, while Infrastructure implements interfaces registered through dependency injection.

## Repository structure

```text
RestaurantPOS/
├── foodstore-api/                       # .NET 10 backend
│   ├── FoodstoreApi.Core/                # Domain entities, tenancy and constants
│   ├── FoodstoreApi.Usecase/             # Services, DTOs, interfaces, business rules
│   ├── FoodstoreApi.Infrastructure/      # EF Core, repositories, Redis, storage, migrations
│   └── FoodstoreApi.Web/                 # Controllers, auth, middleware, SignalR, seed data
├── foodstore-store/                      # SvelteKit 2 / Svelte 5 operator experience
│   └── src/routes/
│       ├── pos/                          # POS and checkout
│       ├── kitchen/                      # Kitchen display system
│       └── order/[organization]/[branch]/ # Public kiosk/table-QR ordering
├── foodstore-admin/                      # Next.js 16 / React 19 admin BFF
│   └── src/app/admin/
│       ├── food/                         # Menu, orders, payments, finance, organizations
│       ├── crm/                          # Customers and loyalty
│       ├── employees/                    # Employees, roles, permissions
│       └── cms/                          # Content, media, tags, settings
├── foodstore-landingpage/                # Astro 7 marketing site
├── scripts/                              # PostgreSQL initialization and demo catalogue scripts
├── docs/                                 # Architecture, API, standards, operations/runbooks
├── docker-compose.yml                    # Full local stack orchestration
└── .env.example                          # Environment-variable template (no secrets)
```

## Applications and local URLs

| Application | Purpose | Local development URL | Docker/Traefik URL |
| --- | --- | --- | --- |
| `foodstore-api` | REST API, SignalR, auth, domain logic | `http://localhost:5142` | `http://api.localhost` |
| `foodstore-store` | POS, kitchen, public ordering | `http://localhost:5173` | `http://store.localhost` |
| `foodstore-admin` | Back-office administration | `http://localhost:3000` | `http://admin.localhost` |
| `foodstore-landingpage` | Public marketing site | `http://localhost:4321` | `http://localhost` |

API REST routes have a `/v2` prefix (for example, `http://localhost:5142/v2/api/health`). SignalR is served separately at `/hubs/app`.

## Technology

| Layer | Main technology |
| --- | --- |
| Store frontend | Svelte 5, SvelteKit 2, TypeScript 6, Vite 8, Tailwind CSS 4, SignalR |
| Admin frontend | Next.js 16, React 19, Better Auth, shadcn/ui, Tailwind CSS 4, Drizzle |
| Landing page | Astro 7, TypeScript, Vite 8 |
| Backend | ASP.NET Core/.NET 10, EF Core 10, Npgsql, JWT, SignalR, ML.NET |
| Data & infrastructure | PostgreSQL 18, Redis 8, Azure Blob Storage or RustFS/S3, Docker Compose, Traefik |

## Quick start with Docker

### Prerequisites

- Docker Desktop with Docker Compose
- Hosts that resolve `*.localhost` (modern browsers generally do this automatically)

### Start the stack

```bash
git clone https://github.com/qtuanph/Foodstore.git
cd Foodstore
copy .env.example .env
# Edit .env and replace every YOUR_VALUE_HERE value.
docker compose up -d --build
```

The default object-storage provider is Azure Blob. To use the local RustFS/S3 fallback, set `STORAGE_PROVIDER=S3`, provide the S3 variables in `.env`, and start the optional profile:

```bash
docker compose --profile s3 up -d --build
```

## Local development

### Prerequisites

- .NET 10 SDK
- Node.js 22+
- Docker Desktop (for PostgreSQL, Redis, and optional RustFS)

```bash
# Start dependencies
docker compose up -d db redis

# API
cd foodstore-api
dotnet run --project FoodstoreApi.Web --launch-profile http

# In separate terminals, install and run each frontend
cd foodstore-store && npm install && npm run dev
cd foodstore-admin && npm install && npm run dev
cd foodstore-landingpage && npm install && npm run dev
```

For local frontend configuration, copy the values from the root `.env.example` to the ignored root `.env.local`. Set the admin's `foodstore-admin/.env.local` to:

```env
API_PROXY_URL=http://localhost:5142/v2
```

The SvelteKit store calls `http://localhost:5142/v2` directly in local development. The Next.js admin calls same-origin `/api/proxy/*`, and the server-side BFF forwards those requests to the API.

## Test credentials

The API seeder creates the following **development-only** platform user when the database is empty:

| Field | Value |
| --- | --- |
| Username | `root` |
| Email | `root@chipmeo.vn` |
| Password | `abc123` |
| Role | `root` (all permissions) |

Sign in through the admin login page with the username `root`. Change this credential immediately in any shared, staging, or production environment. Do not use it for a public deployment.

The POS customer-registration default password is configured by `PUBLIC_DEFAULT_CUSTOMER_PASSWORD`; its development example is `123456`. This is a convenience default, not a pre-created customer account.

## Configuration and security

- Copy `.env.example` to `.env`; `.env` is intentionally gitignored.
- Use only environment variables for database, JWT, Azure Blob, and S3 credentials. Do not commit real values to `appsettings.json`.
- `Storage__Provider=AzureBlob` is the default production storage configuration. Use `S3` only where its credentials and endpoint are intentionally configured.
- The admin BFF keeps session cookies HttpOnly and forwards API requests internally. Do not change it to browser-to-API token calls.
- Webhook endpoints are public ingress endpoints by design; provider signatures are validated before events are processed.

## Quality checks

Run the relevant check after making changes:

```bash
# SvelteKit store
cd foodstore-store
npm run check
npm run lint
npm run build

# Next.js admin
cd foodstore-admin
npx tsc --noEmit
npm run lint
npm run build

# Astro landing page
cd foodstore-landingpage
npm run build

# .NET API
dotnet build foodstore-api
```

## Operational notes

- The database uses PostgreSQL 18 and EF Core migrations. Docker initializes the database through the configured startup scripts.
- Seed scripts under `scripts/` include demo catalogue data. Review them before running against a non-development database.
- Financial exports and settlement data are scoped by organization and branch authorization.
- E-invoice providers currently provide a testable integration path; production issuance needs a vendor agreement, credentials, and real provider transport implementation.

## Documentation

Project-specific technical material is maintained in [`docs/`](docs/): coding standards, flows and structure, API reference, known errors, technology stack, quick references, rollout plans, and operational runbooks.
