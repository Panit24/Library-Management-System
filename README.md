# Library Management System

An enterprise-style library application built as a learning project:

- **Backend:** ASP.NET Core 8 Web API (C#, EF Core 8, PostgreSQL)
- **Frontend:** React 19 + TypeScript
- **Database:** PostgreSQL 17 with pgAdmin 4
- **Delivery:** Docker Compose for running and testing the whole stack on macOS or Windows

It follows a **three-tier modular monolith** architecture and is covered by unit, integration, database, concurrency and end-to-end tests.

> **Fastest way to try it:** install Docker Desktop, then
> `cp -n .env.example .env` (only once: `-n` never overwrites an existing `.env`), put a real secret in `JWT_SIGNING_KEY` (e.g. the output of `openssl rand -base64 48`), and run `docker compose up -d --build`.
> Open **http://localhost:3000** and sign in with a [demo account](#12-example-test-accounts).

---

## Contents
1. [Setup and installation instructions](#1-setup-and-installation-instructions)
   - [1.1 Installation (macOS / Windows)](#11-installation) · [1.2 Local development](#12-local-development) · [1.3 Docker setup](#13-docker-setup)
   - [1.4 Environment configuration](#14-environment-configuration) · [1.5 Database migrations](#15-database-migrations) · [1.6 Seed data](#16-seed-data)
2. [Solution architecture overview](#2-solution-architecture-overview) · [2.1 Folder structure](#21-project-folder-structure)
3. [Technology stack and rationale](#3-technology-stack-and-rationale)
4. [Assumptions and design decisions](#4-assumptions-and-design-decisions)
5. [Project overview](#5-project-overview)
6. [Functional features](#6-functional-features)
7. [Database design](#7-database-design-overview)
8. [ERD](#8-entity-relationship-diagram)
9. [API documentation](#9-api-documentation)
10. [Logs (Serilog)](#10-logs-serilog)
11. [Testing](#11-testing)
12. [Example test accounts](#12-example-test-accounts)
13. [Troubleshooting](#13-troubleshooting)
14. [How it was built (phase logs)](#14-how-it-was-built)

---

## 1. Setup and installation instructions

### 1.1 Installation
#### Option A: Docker only (recommended; macOS or Windows)
1. Install **Docker Desktop** (current version; on Windows, use the WSL 2 backend) and **Git**.
2. Clone the repository and start the stack:
   ```bash
   git clone https://github.com/Panit24/Library-Management-System.git
   cd Library-Management-System
   cp -n .env.example .env              # first time only; -n won't overwrite an existing .env
                                        # PowerShell: if (!(Test-Path .env)) { Copy-Item .env.example .env }
   # edit .env: set your own passwords and a JWT_SIGNING_KEY (32+ characters, not the "change-me" placeholder;
   # the API refuses to start with it). Generate one: openssl rand -base64 48
   docker compose up -d --build
   ```
3. Open **http://localhost:3000**.

#### Option B: native development tools on macOS
| Tool | Version | Install |
|---|---|---|
| .NET SDK | **8.0.4xx** (pinned by `backend/global.json`) | `brew install --cask dotnet-sdk@8`, or the installer from dot.net |
| Node.js | **22 LTS** (`frontend/.nvmrc`) | `nvm install` in `frontend/`, or the nodejs.org installer |
| PostgreSQL | 15+ (17 recommended) | `brew install postgresql@17`, or use the Docker `db` service on port 5433 |
| Docker Desktop | current (Engine 25+ for Testcontainers) | docker.com |

On **Windows** the same tools are available through their installers or `winget` (`Microsoft.DotNet.SDK.8`, `OpenJS.NodeJS.LTS`, `Docker.DockerDesktop`, `PostgreSQL.PostgreSQL`).

### 1.2 Local development
```bash
# 1) Database (once): create it, apply migrations, load demo data
createdb -h localhost -U postgres library-management-system
cd backend && dotnet tool restore
dotnet ef database update --project src/Library.Infrastructure --startup-project src/Library.Infrastructure
psql -h localhost -U postgres -d library-management-system -f ../database/seed.sql

# 2) API on http://localhost:5080 (Swagger at /swagger)
dotnet run --project src/Library.Api

# 3) Frontend on http://localhost:5173 (proxies /api to :5080)
cd ../frontend && npm install && npm run dev
```
- **Connection string:** `appsettings.Development.json` points to `Host=localhost;Database=library-management-system;Username=postgres` (local trust authentication, no password). If your local PostgreSQL needs a password, keep it out of git:
  ```bash
  cd backend/src/Library.Api
  dotnet user-secrets set "ConnectionStrings:LibraryDb" "Host=localhost;Database=library-management-system;Username=postgres;Password=..."
  ```
- **JWT key:** in Development, a random key is generated at startup if none is configured, so tokens become invalid when the API restarts. To keep a fixed one: `dotnet user-secrets set "Jwt:SigningKey" "<32+ chars>"`.
- **Using the Docker database instead:** `docker compose up -d db`, then use `Host=localhost;Port=5433;Database=library;Username=library;Password=<from .env>`.

### 1.3 Docker setup
| Command | What it does |
|---|---|
| `docker compose up -d --build` | Builds and starts **db → migrator → api → web** and **pgadmin**, in health-checked order |
| `docker compose ps` | Status and health of each service |
| `docker compose logs -f api` | Follow the API's structured logs |
| `docker compose --profile test run --rm tests` | Runs **all backend tests** in a container against a throw-away PostgreSQL |
| `docker compose --profile e2e run --rm e2e` | Runs the **Playwright E2E tests** against the running stack (HTML report in `frontend/playwright-report/`) |
| `docker compose down` | Stops everything; **data is kept** in the `pgdata` volume |
| `docker compose down -v` | Stops and **deletes all data** (fresh start, re-seeded next time) |

| URL | Service |
|---|---|
| http://localhost:3000 | Web app (nginx serves the SPA and proxies `/api`) |
| http://localhost:8081/swagger/index.html | API + Swagger UI (`API_PORT`; bound to 127.0.0.1 only). How to try the APIs: see [section 9](#9-api-documentation) |
| http://localhost:5050 | pgAdmin 4 (127.0.0.1 only). Log in with `PGADMIN_DEFAULT_EMAIL` / `PASSWORD`; the server "Library (Docker)" is pre-registered (database password = `POSTGRES_PASSWORD`) |
| `localhost:5433` | PostgreSQL for your own SQL client (`DB_PORT`; 127.0.0.1 only) |

Only the web app is reachable from other machines on your network. The API, database and pgAdmin listen on localhost only.

How it works, and why each choice was made: [docs/phase-11-docker.md](docs/phase-11-docker.md).

### 1.4 Environment configuration
Docker settings live in `.env`. **It is git-ignored; never commit it.** Start from `.env.example`:

| Variable | Default | Purpose |
|---|---|---|
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | `library`, `library`, *(set it)* | Database and credentials |
| `JWT_SIGNING_KEY` | *(set it, 32+ characters)* | Signs access tokens. Generate one with `openssl rand -base64 48` |
| `PGADMIN_DEFAULT_EMAIL`, `PGADMIN_DEFAULT_PASSWORD` | *(set them)* | pgAdmin login |
| `SEED_DEMO_DATA` | `true` | Load the demo users and books on start-up |
| `WEB_PORT`, `API_PORT`, `PGADMIN_PORT`, `DB_PORT` | 3000, 8080, 5050, 5433 | Host ports. Change any that are already in use |
| `AUTH_RATE_LIMIT` | 30 | Login/registration attempts per client IP per minute |

API settings (`appsettings.json`) can be overridden with environment variables, using `__` for nesting:

| Setting | Example env var | Default |
|---|---|---|
| `ConnectionStrings:LibraryDb` | `ConnectionStrings__LibraryDb` | *(required)* |
| `Jwt:SigningKey` / `Issuer` / `Audience` / `ExpiryMinutes` | `Jwt__ExpiryMinutes=60` | key required outside Development |
| `LoanPolicy:LoanPeriodDays` / `MaxActiveLoansPerUser` | `LoanPolicy__MaxActiveLoansPerUser=5` | 14 / 5 |
| `PasswordHashing:WorkFactor` | | 12 |
| `RateLimiting:AuthPermitLimit` | | 10 |
| `Swagger:Enabled`, `Cors:AllowedOrigins`, `ReverseProxy:TrustForwardedHeaders` | | Development: Swagger on |
| `Database:Seed` (migrator) | `Database__Seed=true` | false |

All important settings are validated at start-up: the app refuses to start with a clear message if, for example, the connection string is missing or the JWT key is too short.

### 1.5 Database migrations
EF Core migrations in `backend/src/Library.Infrastructure/Persistence/Migrations` are the **single source of truth** for the schema.
```bash
cd backend && dotnet tool restore
P=src/Library.Infrastructure

dotnet ef migrations add <Name> --project $P --startup-project $P --output-dir Persistence/Migrations   # after changing the model
dotnet ef database update      --project $P --startup-project $P                                       # apply locally
dotnet ef migrations script --idempotent --project $P --startup-project $P -o ../database/schema.sql  # regenerate the SQL script
```
- The design-time connection comes from `LIBRARY_DB_CONNECTION`, falling back to the local development database.
- **In Docker**, the `migrator` service applies pending migrations automatically before the API starts.
- **Without EF tooling** (e.g. in pgAdmin's Query Tool), run [`database/schema.sql`](database/schema.sql). It is idempotent.

### 1.6 Seed data
[`database/seed.sql`](database/seed.sql) loads demo data:
- 4 users, 23 books, 26 authors, 8 categories, 6 shelves, 29 copies;
- 5 loans: active, overdue and returned.

It's **idempotent** (safe to run repeatedly), because rows are matched by natural keys.
- **Docker:** applied by the migrator when `SEED_DEMO_DATA=true`. To start with an empty library, use `SEED_DEMO_DATA=false` and `docker compose down -v`.
- **Locally:** `psql -h localhost -U postgres -d library-management-system -f database/seed.sql`
- **Integrity self-check:** `psql … -f database/tests/verify-constraints.sql` runs 12 checks and rolls everything back.

The demo data is designed to exercise the filters. For example, *Science Fiction AND Fantasy* → **Dragonflight**, and *Fantasy NOT Children* excludes *The Hobbit*.

## 2. Solution architecture overview
![Solution architecture: components, layers, data flow and key decisions](docs/architecture-diagram.png)

*High-resolution diagram: [docs/architecture-diagram.png](docs/architecture-diagram.png) (source: [docs/architecture-diagram.html](docs/architecture-diagram.html)).*

```mermaid
flowchart LR
  SPA["React SPA<br/>(Presentation)"] -->|"/api · JWT"| NGINX[nginx]
  NGINX --> API
  subgraph API["ASP.NET Core 8 API: modular monolith (Identity · Catalog · Circulation)"]
    direction TB
    P["Presentation<br/>controllers · auth · ProblemDetails · logging"] --> B["Business<br/>application services · validators · domain"] --> D["Data access<br/>EF Core · repositories · locks"]
  end
  D --> DB[("PostgreSQL")]
  MIG["migrator"] --> DB
  PGA["pgAdmin"] --> DB
```
- **Three tiers:**
  - Presentation: `frontend/` and `Library.Api`.
  - Business: `Library.Application` and `Library.Domain`.
  - Data access: `Library.Infrastructure`.
- **Dependency rule:** dependencies point inwards. The domain depends on nothing, and Infrastructure implements interfaces owned by Application (dependency inversion).
- **Composition root:** dependency injection is wired once, in `Program.cs`.

The full diagram, the request flow for borrowing a book and the key decisions are in **[docs/architecture.md](docs/architecture.md)**.

### 2.1 Project folder structure
```
├─ backend/
│  ├─ LibraryManagement.sln · global.json (.NET 8 pin) · Directory.*.props (shared settings, central package versions)
│  ├─ coverage.runsettings · .config/dotnet-tools.json (dotnet-ef, reportgenerator)
│  ├─ src/
│  │  ├─ Library.Domain/          entities & invariants · Identity / Catalog / Circulation
│  │  ├─ Library.Application/     services · DTOs · validators · repository interfaces
│  │  ├─ Library.Infrastructure/  DbContext · configurations · Migrations/ · repositories · BCrypt · JWT · migrator
│  │  └─ Library.Api/             controllers · auth policies · error handling · Program.cs
│  ├─ tests/
│  │  ├─ Library.UnitTests/         96 tests
│  │  └─ Library.IntegrationTests/  125 tests (real PostgreSQL)
│  └─ Dockerfile
├─ frontend/
│  ├─ src/  api/ · auth/ · app/ · components/ · features/{auth,dashboard,catalog,loans,inventory,circulation,users}
│  ├─ e2e/  Playwright journeys · playwright.config.ts
│  └─ Dockerfile · Dockerfile.e2e · nginx.conf
├─ database/  schema.sql (generated) · seed.sql · tests/verify-constraints.sql
├─ docker/pgadmin/servers.json
├─ docs/      architecture · api · erd · testing · requirements · phase logs 01–12
├─ docker-compose.yml · .env.example
└─ README.md
```

## 3. Technology stack and rationale
| Layer | Technology | Why |
|---|---|---|
| API | **.NET 8, ASP.NET Core Web API, C# 12** | Mandated; mature, fast, first-class DI, middleware and OpenAPI |
| ORM | **EF Core 8 + Npgsql** | LINQ → parameterized SQL, migrations, projections; raw SQL where needed (row locks) |
| Database | **PostgreSQL 17** + **pgAdmin 4** | Mandated; partial unique indexes, deferrable constraints, `citext`, `pg_trgm` and ICU collations are all used |
| Auth | **JWT Bearer** (HS256), **BCrypt.Net-Next** | Mandated; stateless tokens, slow salted password hashing |
| Validation | **FluentValidation** | Testable rules outside controllers |
| Logging | **Serilog** | Structured logs, request logging, correlation IDs |
| API docs | **Swashbuckle (Swagger UI)** | Interactive docs with a JWT "Authorize" button |
| Frontend | **React 19 + TypeScript**, **Vite 7** | Mandated; type safety; fast tooling |
| UI kit | **MUI 7** | Accessible, responsive components (tables, autocomplete, dialogs, drawer) |
| State | **TanStack Query** (server state), React Context (session), **URL** (filters), **React Hook Form + Zod** (forms) | The right tool for each kind of state, without a global store |
| HTTP | **Axios** | Interceptors for the token, 401 handling and error normalization |
| Tests | **xUnit**, Shouldly, NSubstitute, **Testcontainers**, WebApplicationFactory · **Vitest** + Testing Library · **Playwright** | Unit → integration → E2E pyramid against a real database and browser |
| Delivery | **Docker** + **Docker Compose**, nginx | One command on macOS/Windows; production-like topology |

The trade-offs behind each choice are written up in [docs/architecture.md](docs/architecture.md) and the phase logs.

## 4. Assumptions and design decisions
These assumptions were approved in Phase 1:

| # | Assumption / decision |
|---|---|
| A1 | A book can have **several authors**; sorting uses the **primary** (first) author |
| A2 | A book can have **several categories**; "tags" are categories |
| A3 | Members **return their own loans** directly (self-service); staff can process any return |
| A4 | Roles: **Admin** (staff + user management), **Librarian**, **Member**. Public registration creates Members only |
| A5 | Object mapping uses explicit DTO factories/projections (no AutoMapper) |
| A6 | Loan period **14 days**, max **5** active loans, *Overdue* derived from the due date, no fines (all configurable) |
| A7 | One `loans` row records both the borrow and the return event |
| A8 | Books and copies are **soft-deleted**; loans are never deleted |
| A9 | `bigint` identity keys |
| A10–A11 | Access tokens only (60 min, no refresh tokens), kept in memory + `sessionStorage` |
| A12 | Tests: xUnit, NSubstitute, Shouldly, Testcontainers, Vitest, Testing Library, Playwright |
| A13 | A separate one-shot **migrator** container applies migrations |
| A16 | An availability filter matches a title when **at least one copy** has the status |
| A17 | The catalog requires sign-in |

Refinements made during implementation, each explained in its phase log:
- `TimeProvider` instead of a custom clock interface.
- A **deferrable** unique constraint for author order.
- An explicit **ICU collation** for A–Z sorting.
- **Pessimistic row locks** (`FOR UPDATE SKIP LOCKED`) for borrowing.
- Forwarded-headers support behind nginx.
- Node 22 instead of 20, because Node 20 has reached end of life.

**Known limitations / next steps:**
- **.NET 8 has been out of support since 10 Nov 2026.** It was kept because it was mandated; upgrade to .NET 10 LTS for production.
- No refresh tokens. Deactivation and role changes still take effect immediately: every request re-checks the account.
- No reservations or holds, and no fines.
- ESLint 9 should be upgraded to 10.

The independent code review and its outcomes are in [docs/phase-12-review.md](docs/phase-12-review.md).

---

## 5. Project overview
A library has **book titles**, each with one or more **physical copies** stored on **shelves**.
- **Members** search the catalog, borrow available copies, return them, and see their history.
- **Librarians and administrators** manage the inventory, lend copies at the desk, process returns and review the complete transaction history.
- **Administrators** also manage user accounts.

The system guarantees that **a physical copy can never be lent to two people at once**, even when many requests arrive at the same moment.

## 6. Functional features
| Area | Features |
|---|---|
| **Authentication & authorization** | Registration and login, JWT access tokens, BCrypt password hashing, roles **Admin / Librarian / Member**, policy-based authorization on every endpoint, login rate limiting |
| **Inventory** | Books with ISBN (validated, normalized), title, ordered authors, publisher, publication year, multiple categories, description. Physical copies with barcode, shelf/location and status (Available, OnLoan, Maintenance, Lost). Create, update and (soft) delete. Authors, publishers, categories and shelves management |
| **Search & filtering** | Server-side search by title, author and ISBN. **Multi-select boolean category filters: ANY (OR), ALL (AND), EXCLUDE (NOT).** Multiple availability statuses (OR). Sorting A–Z / Z–A by title, author last name or author full name. Pagination |
| **Borrowing & returning** | Members borrow any available copy of a title; librarians lend a specific copy by barcode. Unavailable copies are refused. Records the borrow date, due date (14 days) and current borrower. Max 5 active loans; no duplicate active loan of the same title. Returns update availability and record the return date and who received it |
| **Transaction history** | Complete history (user, book, copy, borrow, due and return dates, status Active/Overdue/Returned) with filters, sorting and paging. Personal history for members |
| **Dashboard** | Members: current, overdue and due-soon loans. Staff: inventory and circulation statistics, most overdue loans, recent transactions |
| **UI** | Responsive layout (desktop drawer, mobile menu), role-based navigation, form validation, loading/error/empty states, toasts, URL-bookmarkable searches |

## 7. Database design overview
| Table | Purpose |
|---|---|
| `roles`, `users` | Accounts and roles (Admin, Librarian, Member); `citext` email, unique case-insensitively |
| `books` | **Titles**: ISBN (normalized, unique among active titles), title, publisher, year, soft delete |
| `book_authors` | Many-to-many with `author_order` (1 = primary author, used for sorting) |
| `book_categories` | Many-to-many (enables AND / OR / NOT filters) |
| `book_copies` | **Physical copies**: barcode, shelf, status, soft delete |
| `authors`, `publishers`, `categories`, `shelves` | Reference data |
| `loans` | One row per borrow/return transaction: who borrowed, who issued, who received the return, dates, status |

Integrity is enforced **in the database**, not only in code:
- **Partial unique indexes:** one *open* loan per copy, and per user per title.
- **Composite foreign key:** a loan's book always matches its copy's book.
- **CHECK constraints:** statuses, dates, ISBN format.
- **`RESTRICT` foreign keys + soft delete:** history can never be lost.
- **Trigram (GIN) indexes:** fast "contains" search.

Details: [docs/erd.md](docs/erd.md) · creation script: [database/schema.sql](database/schema.sql).

## 8. Entity relationship diagram
```mermaid
erDiagram
  roles ||--o{ users : has
  users ||--o{ loans : borrows
  publishers ||--o{ books : publishes
  books ||--|{ book_authors : ""
  authors ||--o{ book_authors : ""
  books ||--o{ book_categories : ""
  categories ||--o{ book_categories : ""
  books ||--o{ book_copies : "has copies"
  shelves ||--o{ book_copies : stores
  book_copies ||--o{ loans : "lent in"
```
The full ERD with columns, keys and every constraint is in **[docs/erd.md](docs/erd.md)**.

## 9. API documentation
- **Swagger UI:** http://localhost:8081/swagger/index.html (Docker; the port is `API_PORT` in `.env`) or http://localhost:5080/swagger (`dotnet run`).

  To try the APIs, follow these steps:
  1. Expand **Auth → `POST /api/v1/auth/login` → Try it out**.
  2. Replace the example body with:
     ```json
     { "email": "admin@library.local", "password": "Admin123!" }
     ```
     Then click **Execute**.
  3. Copy the `accessToken` value from the response, without the quotes.
  4. Click the green **Authorize** 🔒 button at the top right, paste the token, then click **Authorize → Close**.
  5. Now **Try it out** works on any endpoint, for example `GET /api/v1/books` or `GET /api/v1/loans`.
- **Reference:** [docs/api.md](docs/api.md) covers every endpoint, the role required, search and history parameters, error format and status codes, and curl examples.

Errors always use RFC 7807 **ProblemDetails**, including a `correlationId` that matches the server logs.

## 10. Logs (Serilog)
Every log event goes to the **console** (readable text) and to a daily **JSON file** (`library-api-YYYYMMDD.json`, one event per line, kept 14 days).

| Running with | Console | JSON files |
|---|---|---|
| Docker | `docker compose logs -f api` (or Docker Desktop → Containers → api → Logs) | Inside the container at `/app/logs/`. Copy to your machine with `docker compose cp api:/app/logs ./api-logs` (git-ignored). Removed by `docker compose down` |
| `dotnet run` | the terminal | `backend/src/Library.Api/logs/` |

```bash
docker compose logs api --since 30m | grep -v /health              # hide the 10-second health checks
docker compose logs api | grep <correlationId>                      # every line of one request
jq 'select(.["@l"]=="Error")' api-logs/library-api-*.json           # real failures only
```
**Time zone:** the console shows times in the `TZ` set in `.env` (e.g. `Asia/Bangkok`). The JSON files always use **UTC** (`@t` ends in `Z`), the standard for machine-readable logs. To read them in Thailand time (UTC+7):
```bash
jq -r '[(.["@t"][0:19]+"Z" | fromdateiso8601 + 25200 | strftime("%Y-%m-%d %H:%M:%S")), (.["@l"] // "INF"), (.StatusCode // ""), (.RequestPath // .["@mt"][0:60])] | @tsv' api-logs/library-api-*.json
```

**Levels:** expected outcomes (400/404/409) are logged once at *Information* by `GlobalExceptionHandler`. **Error** means a real 500 and includes the stack trace. The framework's duplicate error logs for handled exceptions are switched off in `appsettings.json`.

## 11. Testing
| Suite | Command | Count |
|---|---|---|
| Backend unit | `cd backend && dotnet test tests/Library.UnitTests` | 96 |
| Backend integration (real PostgreSQL via Testcontainers) | `cd backend && dotnet test tests/Library.IntegrationTests` | 125 |
| …without Docker / with an old Docker engine | `TEST_DB_CONNECTION="Host=localhost;Database=postgres;Username=postgres" dotnet test` | |
| …fully in Docker (no .NET needed) | `docker compose --profile test run --rm tests` | 221 |
| Frontend unit/component | `cd frontend && npm test` (coverage: `npm run test:coverage`) | 28 |
| End-to-end (Playwright) | `docker compose --profile e2e run --rm e2e`, or locally `E2E_BASE_URL=http://localhost:5173 npm run e2e` | 10 |

The suites cover auth and the RBAC matrix, CRUD, every search filter and sort order, borrowing and returning rules, history, **concurrency** (20 parallel borrowers for the last copy → exactly one loan), **database constraints** and the **seed script**.

Backend coverage is **94.8% of lines**. The strategy, conventions and coverage commands are in **[docs/testing.md](docs/testing.md)**.

## 12. Example test accounts
Created by the demo seed. **For development and demos only.**

| Role | Email | Password | Can… |
|---|---|---|---|
| Admin | `admin@library.local` | `Admin123!` | everything a librarian can, plus manage users and roles |
| Librarian | `librarian@library.local` | `Librarian123!` | manage inventory, lend and return at the desk, view all history |
| Member | `alice@library.local` | `Member123!` | search, borrow, return, own history (has active and overdue loans) |
| Member | `bob@library.local` | `Member123!` | same (holds the only copy of *The Hitchhiker's Guide*) |

You can also register new member accounts from the sign-in page.

## 13. Troubleshooting
| Symptom | Fix |
|---|---|
| `port is already allocated` | Change `WEB_PORT` / `API_PORT` / `PGADMIN_PORT` / `DB_PORT` in `.env` |
| `set JWT_SIGNING_KEY in .env` when starting | Copy `.env.example` to `.env` and fill in the values |
| `api` unhealthy; its log says *"still contains the placeholder"* | Replace `JWT_SIGNING_KEY` in `.env` with a real secret (`openssl rand -base64 48`), then `docker compose up -d` |
| Integration tests: *client version 1.44 is too new* | Your Docker engine is older than Testcontainers supports. Update Docker Desktop, set `TEST_DB_CONNECTION`, or use the Compose `test` profile |
| Login returns 429 | The rate limit was hit; wait a minute (or raise `AUTH_RATE_LIMIT` locally) |
| `migrator` exits with code 139 (or 1); its log says *password authentication failed for user "library"* | `.env` was replaced (e.g. `cp .env.example .env` run again) but the `pgdata` volume still has the old password: Postgres sets it only on first start. Restore the old `POSTGRES_PASSWORD`, or keep the new one and run `docker compose exec db psql -U library -d library -c "ALTER USER library WITH PASSWORD '<new>'"`, or wipe the demo data with `docker compose down -v` |
| Need a completely fresh demo | `docker compose down -v && docker compose up -d --build` |
| pgAdmin asks for the server password | It's `POSTGRES_PASSWORD` from `.env` |
| Windows: odd line-ending errors | Clone with Git's default settings; `.gitattributes` enforces LF where it matters |

## 14. How it was built
The project was developed in 12 reviewed phases, each with a learning log explaining the objective, design decisions, alternatives, verification and lessons learned:

| Phase | Log |
|---|---|
| 1 | [Requirements analysis & architecture](docs/phase-01-architecture.md) |
| 2 | [Database schema & ERD](docs/phase-02-database.md) |
| 3 | [Backend setup & infrastructure](docs/phase-03-backend-infrastructure.md) |
| 4 | [Authentication & authorization](docs/phase-04-authentication.md) |
| 5 | [Book inventory](docs/phase-05-inventory.md) |
| 6 | [Search, filtering, sorting, paging](docs/phase-06-search.md) |
| 7 | [Borrowing & returning](docs/phase-07-borrowing.md) |
| 8 | [Transaction history](docs/phase-08-history.md) |
| 9 | [React frontend](docs/phase-09-frontend.md) |
| 10 | [Testing](docs/phase-10-testing.md) · [strategy](docs/testing.md) |
| 11 | [Docker & E2E](docs/phase-11-docker.md) |
| 12 | [Documentation & code review](docs/phase-12-review.md) |
