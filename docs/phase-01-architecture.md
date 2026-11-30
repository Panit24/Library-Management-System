# Phase 1: Requirements Analysis & Architecture Design
Library Management System (learning project)

> **Status:** ✅ Approved on 2026-11-30. All assumptions A1–A17 were accepted as written.
> **Source of truth:** `docs/requirements.md`, plus the mandatory constraints in the project brief.
> Later phases record refinements in their own `docs/phase-NN-*.md` logs.

---

## 1. Requirements Analysis

### 1.1 Goal
Build an enterprise-style Library Management System with these parts:
- an ASP.NET Core (.NET 8) REST API
- a React + TypeScript single-page app (SPA)
- a PostgreSQL database administered with pgAdmin 4

It must follow a strict three-tier architecture, organized as a modular monolith. It must be fully tested (unit, integration, API, DB, and concurrency tests). It must also be runnable and testable with Docker Compose on macOS and Windows.

### 1.2 Actors
| Actor | Source | Capabilities |
|---|---|---|
| **Librarian / Administrator** | req §1 | Manage inventory; add, update, and delete books; assign books to users; process returns; view all borrowing and return history |
| **End User (Member)** | req §1 | Search books, view details, borrow, return own loans, view own history |
| Anonymous visitor | implied | Register and log in only |

### 1.3 Environment findings (current machine)
| Tool | Installed | Needed | Action |
|---|---|---|---|
| .NET SDK | 9.0.102 only | **.NET 8 SDK** (mandatory) | Install the .NET 8 SDK side by side. A `global.json` will pin the SDK to 8.0.x |
| Node.js | v16.10 | 20.19+ / 22.12+ (Vite 6/7 requirement) | Install **Node 22 LTS** (via nvm or Homebrew). Node 20 reached end of life in April 2026 |
| Docker / Compose | 20.10.16 / v2.6.0 | Compose v2.20+ recommended (healthcheck `depends_on`, profiles) | Update Docker Desktop |
| psql | 14 (Homebrew) | Optional (we use the container) | None |

> ⚠️ **Important risk: .NET 8 end of support.** .NET 8 LTS (and EF Core 8) reached **end of support on 10 Nov 2026**, which is before today. It still works fully, but Microsoft no longer ships security patches for it. Per your mandate, **I will keep .NET 8**. This is acceptable for a learning project. For production, you would later migrate to .NET 10 LTS, which is a low-effort upgrade with this architecture. *No change without your approval.*

### 1.4 Gaps and ambiguities found in the original requirements
These are the points that need your decision. They are summarized in §18.
1. **"Author" is singular**, but real books often have several authors. Sorting by author needs a single, well-defined author per book.
2. **"Availability Status" on a book vs. physical copies.** Your brief requires book copies. Status then lives on each copy, and the title's availability is derived from its copies.
3. **"Sci-Fi AND Fantasy"** only makes sense if a book can have **many categories**. The requirement lists "Category / Genre" in the singular.
4. **"Exclude specific tags/categories".** There is no separate *Tag* concept in the requirements. I treat tags and categories as the same thing.
5. **"Librarian / Administrator"** is one bullet. It is unclear whether these are one role or two.
6. **Due dates, overdue handling, borrowing limits, and fines are not specified.** A "Transaction status" requirement suggests at least Active, Returned, and Overdue.
7. **"End user can return borrowed books"** vs. **"Librarian processes book returns".** Both must exist, and their semantics need to be defined.
8. **Deleting books that have loan history.** A hard delete would destroy the "complete history" that §5 of the requirements demands.
9. **User registration** is not specified, so it is unclear how members and librarians get accounts.
10. **"PostgreSQL through pgAdmin4".** pgAdmin is an admin GUI, not a database. Both will be provided.
11. **Dashboard** appears in your brief (§7) but not in `requirements.md`. Its content needs defining.
12. The **folder name contains a typo and a space** ("Libray Management System"). Spaces in paths occasionally break CLI tools and Docker bind mounts on Windows. I recommend renaming the folder to `library-management-system` (optional).

---

## 2. Functional Requirements Checklist
Legend: **FR-xx** IDs are referenced by the tests and the roadmap.

| ID | Requirement | Design element | Phase | Tests |
|---|---|---|---|---|
| FR-01 | Secure authentication (JWT) | `POST /auth/login`, JwtBearer middleware | 4 | Unit + Integ |
| FR-02 | Bcrypt password hashing | `IPasswordHasher` → BCrypt (work factor 12) | 4 | Unit |
| FR-03 | Roles: Librarian/Admin, End User | `roles` table + policies | 2, 4 | Integ |
| FR-04 | Role-based endpoint authorization | Policies `RequireStaff`, `RequireAdmin`, `RequireMember` | 4 | Integ (401/403) |
| FR-05 | Create, update, delete books | `/books` CRUD (staff) | 5 | Unit + Integ |
| FR-06 | Book fields: ISBN, Title, Author, Publisher, Year, Category, Shelf, Status | `books`, `book_authors`, `book_categories`, `book_copies`, `shelves` | 2, 5 | Integ |
| FR-07 | Track physical availability | `book_copies.status` + derived title availability | 5, 7 | Unit + Integ |
| FR-08 | Assign books to shelves/locations | `book_copies.shelf_id`, `/copies/{id}` | 5 | Integ |
| FR-09 | Search by Title / Author / ISBN | `GET /books?title=&author=&isbn=&q=` | 6 | Integ |
| FR-10 | Filter by Category (multi-select, AND / OR / NOT) | `categoriesAny`, `categoriesAll`, `categoriesExclude` | 6 | Unit + Integ |
| FR-11 | Filter by Availability (multi-select, OR) | `statuses[]` | 6 | Integ |
| FR-12 | Server-side pagination | `page`, `pageSize` → `PagedResult<T>` | 6 | Integ |
| FR-13 | Sort Title A–Z / Z–A | `sort=title_asc|title_desc` | 6 | Integ |
| FR-14 | Sort Author Last / Full Name A–Z / Z–A | `sort=author_last_asc|…|author_full_desc` | 6 | Integ |
| FR-15 | Assign books to users (librarian) | `POST /loans` (staff) | 7 | Unit + Integ |
| FR-16 | Member self-borrow | `POST /loans/borrow` | 7 | Unit + Integ |
| FR-17 | Prevent borrowing unavailable books | Service rule + conditional update + partial unique index | 7 | Unit + Integ + **concurrency** |
| FR-18 | Record borrowing date, track current borrower | `loans.borrowed_at`, `loans.borrower_id` | 7 | Integ |
| FR-19 | Process returns, update availability, record return date | `POST /loans/{id}/return` | 7 | Unit + Integ |
| FR-20 | Maintain historical borrowing records | Loans never deleted; books and copies soft-deleted | 2, 7 | Integ |
| FR-21 | Transaction history: user, book, borrow date, return date, status | `GET /loans` (staff), `GET /loans/me` | 8 | Integ |
| FR-22 | Personal borrowing history | `GET /loans/me` | 8 | Integ |
| FR-23 | Dashboard (brief §7) | `GET /dashboard/summary` (role-aware) | 8, 9 | Integ |
| FR-24 | View book details | `GET /books/{id}` | 5 | Integ |

## 3. Technical Requirements Checklist
| ID | Requirement | How it is addressed | Phase |
|---|---|---|---|
| TR-01 | .NET 8, C#, ASP.NET Core Web API | `net8.0` TFM, `global.json` pin | 3 |
| TR-02 | EF Core 8 + Npgsql | `Npgsql.EntityFrameworkCore.PostgreSQL` 8.x | 3 |
| TR-03 | Three-tier architecture | Presentation (Api + React) → Business (Application + Domain) → Data Access (Infrastructure) | 3 |
| TR-04 | Modular monolith | Modules **Identity**, **Catalog**, **Circulation** as folders/namespaces in each layer | 3 |
| TR-05 | Services + Repository (only where useful) | Repositories for aggregates with rules (Books, Copies, Loans, Users). Read/query services use EF directly via a query interface | 3, 5 |
| TR-06 | SOLID, SoC, DI | Constructor injection, interfaces at layer boundaries, `AddApplication()` / `AddInfrastructure()` | 3 |
| TR-07 | Centralized exception handling | `IExceptionHandler` → RFC 7807 `ProblemDetails` | 3 |
| TR-08 | Structured logging | Serilog (JSON console + rolling file), request logging, correlation ID | 3 |
| TR-09 | DTOs + mapping; never expose entities | Request/response records + explicit mapping extensions | 3, 5 |
| TR-10 | Input validation | FluentValidation (backend, authoritative) + Zod (frontend, UX only) | 4–9 |
| TR-11 | Swagger / OpenAPI | Swashbuckle with JWT "Authorize" button | 3 |
| TR-12 | EF Core migrations | `dotnet ef migrations`, plus a migration bundle for Docker | 2, 3 |
| TR-13 | Async DB operations | All repository and service methods `async` with `CancellationToken` | 3+ |
| TR-14 | SQL injection protection | LINQ / parameterized queries only; whitelisted sort keys; no string-built SQL | 6 |
| TR-15 | Proper HTTP status codes | Table in §10 | 4–8 |
| TR-16 | React + TypeScript, responsive | Vite + React + TS strict + MUI | 9 |
| TR-17 | Loading / error / empty states; API error handling | Shared `<QueryState>` component; Axios interceptor → toast | 9 |
| TR-18 | No business logic in the frontend | UI only displays the API's decisions (e.g. `canBorrow` flag, availability) | 9 |
| TR-19 | xUnit unit + integration + API + DB tests | `Library.UnitTests`, `Library.IntegrationTests` (Testcontainers) | 10 |
| TR-20 | Concurrent-borrow test | N parallel borrow requests on one copy → exactly 1 success | 10 |
| TR-21 | Docker: frontend, backend, Postgres, pgAdmin | `docker-compose.yml` | 11 |
| TR-22 | Dockerfiles, env vars, `.env.example`, DB init, seed, health checks, volumes | §15 | 11 |
| TR-23 | macOS + Windows | Multi-arch official images, `.gitattributes` (LF), no host-specific paths | 11 |
| TR-24 | No committed secrets | `.env` gitignored; `.env.example` only; user-secrets for local dev | 3, 11 |
| TR-25 | Documentation: README (17 sections), architecture diagram, ERD, API docs, SQL script | `README.md`, `docs/*` | every phase, finalized in 12 |

---

## 4. High-Level System Architecture

**Style:** a three-tier **modular monolith**. There is one deployable API. Inside it, code is split into **layers** (horizontal: Presentation → Business → Data Access) and **modules** (vertical: Identity, Catalog, Circulation).

| Tier | Projects | Responsibility |
|---|---|---|
| **Presentation** | `frontend/` (React SPA), `Library.Api` | UI. HTTP endpoints, authN/authZ middleware, request/response DTO binding, ProblemDetails, Swagger |
| **Business** | `Library.Application`, `Library.Domain` | Use-case services, validation, business rules, domain entities and invariants, repository interfaces |
| **Data Access** | `Library.Infrastructure` | EF Core DbContext, entity configurations, migrations, repositories, BCrypt and JWT implementations, seeding |

**Dependency rule:** `Api → Application → Domain` and `Infrastructure → Application/Domain`. The Business layer never references EF Core or ASP.NET. This is the Dependency Inversion principle: Infrastructure *implements* interfaces that the Business layer *owns*. `Library.Api` is the **composition root** where DI wires everything together.

**Module boundaries:**
- **Identity:** users, roles, registration, login, JWT
- **Catalog:** books, authors, publishers, categories, shelves, copies, search
- **Circulation:** loans (borrow/return), transaction history, dashboard stats

Modules communicate through Application-layer service interfaces, not by reaching into each other's tables. For example, Circulation calls `ICopyAvailabilityService` rather than writing Catalog tables directly. This keeps a future split into microservices possible without paying that cost now.

**Why a modular monolith rather than microservices?** It has one deployment, one database, and simple transactions. Transactions matter a great deal for atomic borrowing. It still gives clean boundaries. Microservices would add network failure modes, distributed transactions, and operational overhead that a library system does not need.

**Why four projects rather than one project per module?** Projects enforce the three-tier boundaries at compile time, which is your mandated architecture. Module folders inside each project give vertical separation without creating 12+ projects, which would be overengineering for this size. *Alternative:* one project set per module (Catalog.Api / Catalog.Application / …). That is stronger isolation at higher complexity, and it can be done later if needed.

## 5. Mermaid Architecture Diagram

```mermaid
flowchart LR
  subgraph Client["Browser"]
    SPA["React + TypeScript SPA<br/>(React Router, TanStack Query, MUI)"]
  end

  subgraph Docker["Docker Compose network"]
    NGINX["web: nginx<br/>serves SPA + proxies /api"]
    subgraph API["api: ASP.NET Core 8 (Modular Monolith)"]
      direction TB
      P["PRESENTATION<br/>Controllers · JWT middleware · Authorization policies<br/>Exception handler (ProblemDetails) · Serilog · Swagger"]
      B["BUSINESS<br/>Application services · FluentValidation · DTOs/Mapping<br/>Domain entities & rules<br/>Modules: Identity | Catalog | Circulation"]
      D["DATA ACCESS<br/>EF Core 8 DbContext · Repositories · Migrations<br/>BCrypt hasher · JWT token service · Seeder"]
      P --> B --> D
    end
    MIG["migrator (one-shot)<br/>EF Core migration bundle + seed"]
    DB[("db: PostgreSQL 17<br/>volume: pgdata")]
    PGA["pgadmin: pgAdmin 4"]
  end

  SPA -- "HTTPS/JSON + Bearer JWT" --> NGINX
  NGINX -- "/api/*" --> P
  D -- "Npgsql (parameterized SQL)" --> DB
  MIG -- "apply migrations, seed" --> DB
  PGA -- "admin GUI" --> DB
```

**Request data flow (example: a member borrows a book):**
1. The SPA calls `POST /api/v1/loans/borrow` with the JWT.
2. Middleware validates the token, and the `RequireMember` policy passes.
3. The controller maps the request DTO and calls `LoanService.BorrowAsync`.
4. FluentValidation runs, then the business rules run.
5. The repository opens a transaction and claims an available copy with a conditional update. It inserts the loan and commits.
6. The service maps the result to `LoanDto`, and the controller returns `201 Created`.
7. Any failure becomes a domain exception. The exception handler turns it into `409 ProblemDetails`, and Serilog logs it with the correlation ID.

## 6. Proposed Backend Solution Structure

```
backend/
├─ global.json                      # pins .NET SDK 8.0.x
├─ LibraryManagement.sln
├─ Directory.Build.props            # nullable, warnings-as-errors, LangVersion, analyzers
├─ src/
│  ├─ Library.Domain/               # BUSINESS (core) – no external deps
│  │  ├─ Common/  (Entity base, DomainException types, IClock)
│  │  ├─ Identity/ (User, Role, RoleName)
│  │  ├─ Catalog/  (Book, Author, Publisher, Category, Shelf, BookCopy, CopyStatus)
│  │  └─ Circulation/ (Loan, LoanStatus, LoanPolicy)
│  ├─ Library.Application/          # BUSINESS (use cases)
│  │  ├─ Common/  (PagedResult, ICurrentUser, IUnitOfWork, exceptions, ValidationBehavior helpers)
│  │  ├─ Identity/ (AuthService, UserService, DTOs, Validators, IUserRepository, IPasswordHasher, ITokenService)
│  │  ├─ Catalog/  (BookService, BookQueryService, CopyService, LookupServices, DTOs, Validators, BookSearchCriteria, mapping)
│  │  ├─ Circulation/ (LoanService, LoanQueryService, DashboardService, DTOs, Validators, ILoanRepository)
│  │  └─ DependencyInjection.cs     # AddApplication()
│  ├─ Library.Infrastructure/       # DATA ACCESS
│  │  ├─ Persistence/ (LibraryDbContext, Configurations/*, Migrations/, Seed/)
│  │  ├─ Identity/ (UserRepository, BcryptPasswordHasher, JwtTokenService)
│  │  ├─ Catalog/  (BookRepository, BookSearchQuery – IQueryable filter builder)
│  │  ├─ Circulation/ (LoanRepository)
│  │  └─ DependencyInjection.cs     # AddInfrastructure(config)
│  └─ Library.Api/                  # PRESENTATION
│     ├─ Controllers/ (Auth, Users, Books, Copies, Authors, Publishers, Categories, Shelves, Loans, Dashboard)
│     ├─ Auth/ (Policies, CurrentUser from ClaimsPrincipal)
│     ├─ Errors/ (GlobalExceptionHandler → ProblemDetails)
│     ├─ Extensions/ (Swagger, Serilog, HealthChecks, RateLimiting)
│     ├─ appsettings*.json  (no secrets)
│     └─ Program.cs                 # composition root
└─ tests/
   ├─ Library.UnitTests/            # services, validators, domain rules (no DB)
   └─ Library.IntegrationTests/     # WebApplicationFactory + Testcontainers PostgreSQL
```

**Repository usage (no overengineering):**
- **Write side:** `IBookRepository`, `ICopyRepository`, `ILoanRepository`, `IUserRepository`, plus `IUnitOfWork`. These exist because they encapsulate concurrency-sensitive SQL (the conditional copy claim) and keep services unit-testable.
- **Read side:** `IBookQueryService` / `ILoanQueryService` are implemented in Infrastructure as projection queries straight to DTOs. A generic `IRepository<T>` is **not** used, because it adds no value over `DbSet<T>`.

**Backend libraries (with justification):**
| Library | Why it is needed | Alternative |
|---|---|---|
| `Npgsql.EntityFrameworkCore.PostgreSQL` 8.x | Mandatory EF Core provider | none |
| `EFCore.NamingConventions` 8.x | snake_case table/column names, which is idiomatic in Postgres and easier in pgAdmin | manual `HasColumnName` calls |
| `Microsoft.AspNetCore.Authentication.JwtBearer` 8.x | Mandatory JWT validation middleware | none |
| `BCrypt.Net-Next` | Mandatory bcrypt hashing | ASP.NET Identity hasher (PBKDF2, not bcrypt) |
| `FluentValidation` | Testable, composable validation rules kept out of controllers | DataAnnotations (weaker for cross-field rules) |
| `Serilog.AspNetCore` (+ Console/File sinks) | Structured logging and request logging | built-in `ILogger` only (less structured output) |
| `Swashbuckle.AspNetCore` | Swagger UI (the .NET 8 default template) | NSwag |
| `AspNetCore.HealthChecks.NpgSql` | Readiness probe that checks the DB | custom check |
| **Mapping: hand-written extension methods** | Explicit, compile-time safe, no magic, no license issue (AutoMapper ≥15 is commercial) | Mapster (free, less code). *Decision A5* |

## 7. Proposed Frontend Structure

```
frontend/
├─ src/
│  ├─ app/        (App.tsx, router.tsx, providers.tsx, theme.ts)
│  ├─ api/        (httpClient.ts – Axios + JWT/401 interceptors, problemDetails.ts, queryKeys.ts)
│  ├─ auth/       (AuthContext.tsx, ProtectedRoute.tsx, RoleGuard.tsx, useAuth.ts)
│  ├─ features/
│  │  ├─ auth/        (LoginPage, RegisterPage, schemas.ts)
│  │  ├─ dashboard/   (DashboardPage – member/staff variants)
│  │  ├─ catalog/     (CatalogPage, BookDetailsPage, FilterPanel, SortSelect, BookCard, useBookSearch.ts – URL-synced filters)
│  │  ├─ loans/       (MyLoansPage, BorrowButton, ReturnButton)
│  │  ├─ inventory/   (InventoryPage, BookFormDialog, CopiesTable, LookupsPage)   [staff]
│  │  └─ circulation/ (AssignBookPage, ReturnsPage, TransactionHistoryPage)     [staff]
│  ├─ components/ (Layout, NavBar (role-based), QueryState (loading/error/empty), ConfirmDialog, Pagination)
│  └─ types/      (API DTO types)
├─ tests/ (Vitest + React Testing Library + MSW)
├─ e2e/   (Playwright – Phase 11)
├─ Dockerfile, nginx.conf, vite.config.ts, tsconfig.json
```

**State management approach:**
- **Server state** (books, loans): TanStack Query handles caching, pagination, and refetch after a mutation.
- **Auth state:** React Context.
- **Filter/sort/page state:** URL query string, so it is bookmarkable and works with the back button.
- **Form state:** React Hook Form.
- There is no global store, because there is no client-only global state that needs one.

**Frontend libraries (with justification):**
| Library | Why | Alternative |
|---|---|---|
| Vite | Fast dev server and build; the official React tooling recommendation | Next.js (adds SSR we don't need) |
| React Router | Page routing and role-guarded routes | TanStack Router |
| TanStack Query | Server-state cache, loading/error states, pagination, invalidation | Redux Toolkit + RTK Query (more boilerplate) |
| Axios | Interceptors for the JWT header and global 401/ProblemDetails handling | fetch wrapper |
| React Hook Form + Zod | Performant forms with typed schema validation | Formik + Yup |
| MUI (Material UI) | Responsive grid, accessible components, data tables, dialogs out of the box | Tailwind + shadcn/ui (more styling work) |
| Vitest + RTL + MSW | Component tests with mocked HTTP | Jest |
| Playwright | Browser E2E against the Docker stack | Cypress |

## 8. Initial Database Entity List

| Entity / table | Module | Purpose |
|---|---|---|
| `roles` | Identity | Admin, Librarian, Member (lookup table) |
| `users` | Identity | Accounts; FK → roles |
| `authors` | Catalog | First and last name (supports last-name sorting) |
| `publishers` | Catalog | Normalized publisher names |
| `categories` | Catalog | Genres/categories |
| `shelves` | Catalog | Physical locations (code, floor, section) |
| `books` | Catalog | The **title** (bibliographic record): ISBN, title, publisher, year |
| `book_authors` | Catalog | M:N books↔authors with `author_order` (1 = primary) |
| `book_categories` | Catalog | M:N books↔categories |
| `book_copies` | Catalog | **Physical copies**: barcode, shelf, status |
| `loans` | Circulation | Borrowing **and** returning transaction (one row per borrow→return lifecycle) |

## 9. Proposed ERD (Mermaid)

```mermaid
erDiagram
  ROLES ||--o{ USERS : "has"
  USERS ||--o{ LOANS : "borrows (borrower_id)"
  USERS ||--o{ LOANS : "issues (issued_by_id)"
  USERS |o--o{ LOANS : "receives return (returned_to_id)"
  PUBLISHERS |o--o{ BOOKS : "publishes"
  BOOKS ||--|{ BOOK_AUTHORS : ""
  AUTHORS ||--o{ BOOK_AUTHORS : ""
  BOOKS ||--o{ BOOK_CATEGORIES : ""
  CATEGORIES ||--o{ BOOK_CATEGORIES : ""
  BOOKS ||--o{ BOOK_COPIES : "has physical"
  SHELVES ||--o{ BOOK_COPIES : "located on"
  BOOK_COPIES ||--o{ LOANS : "lent in"
  BOOKS ||--o{ LOANS : "denormalized book_id"

  ROLES {
    smallint id PK
    varchar name UK
  }
  USERS {
    bigint id PK
    citext email UK
    varchar password_hash
    varchar first_name
    varchar last_name
    smallint role_id FK
    boolean is_active
    timestamptz created_at
    timestamptz updated_at
  }
  AUTHORS {
    bigint id PK
    varchar first_name
    varchar last_name
  }
  PUBLISHERS {
    bigint id PK
    varchar name UK
  }
  CATEGORIES {
    bigint id PK
    varchar name UK
    varchar slug UK
  }
  SHELVES {
    bigint id PK
    varchar code UK
    varchar name
    varchar floor
    varchar section
  }
  BOOKS {
    bigint id PK
    varchar isbn UK
    varchar title
    bigint publisher_id FK
    smallint publication_year
    text description
    timestamptz created_at
    timestamptz updated_at
    timestamptz deleted_at
  }
  BOOK_AUTHORS {
    bigint book_id PK, FK
    bigint author_id PK, FK
    smallint author_order
  }
  BOOK_CATEGORIES {
    bigint book_id PK, FK
    bigint category_id PK, FK
  }
  BOOK_COPIES {
    bigint id PK
    bigint book_id FK
    varchar barcode UK
    bigint shelf_id FK
    varchar status
    timestamptz acquired_at
    timestamptz deleted_at
  }
  LOANS {
    bigint id PK
    bigint copy_id FK
    bigint book_id FK
    bigint borrower_id FK
    bigint issued_by_id FK
    bigint returned_to_id FK
    timestamptz borrowed_at
    timestamptz due_at
    timestamptz returned_at
    varchar status
  }
```

**Key relationships and decisions:**
- **Title vs. copy.** `books` is the bibliographic record and `book_copies` are the physical items. Availability belongs to the **copy**, and the title's availability is *derived* (`available_copies > 0`). This avoids storing a duplicated status that can drift out of sync.
- **Shelf on the copy, not the title.** Different copies of the same title can sit in different locations.
- **`loans` holds both events.** The borrow is recorded as `borrowed_at` + `issued_by_id`, and the return as `returned_at` + `returned_to_id`. One row per lifecycle makes history queries trivial and keeps the pair consistent. *Decision A7.*
- **Integrity constraints:**
  - `UNIQUE (isbn)`, `UNIQUE (barcode)`, `UNIQUE (email)` (citext: case-insensitive), `UNIQUE (book_id, author_order)`
  - `CHECK (publication_year BETWEEN 1000 AND extract(year from now())+1)`, `CHECK (status IN (...))`
  - `CHECK ((status='Returned') = (returned_at IS NOT NULL))`, `CHECK (returned_at >= borrowed_at)`, `CHECK (due_at > borrowed_at)`
- **Duplicate-active-loan protection, enforced by the database:**
  - `CREATE UNIQUE INDEX ux_loans_active_copy ON loans(copy_id) WHERE returned_at IS NULL`. A copy can never have two open loans.
  - `CREATE UNIQUE INDEX ux_loans_active_user_book ON loans(borrower_id, book_id) WHERE returned_at IS NULL`. A user cannot hold two copies of the same title at once.
  - `loans.book_id` is denormalized to make the second index possible. It is kept consistent by a **composite FK** `(copy_id, book_id) → book_copies(id, book_id)`, so the copy and the title can never disagree.
- **History is never lost.** `ON DELETE RESTRICT` applies to all FKs from `loans`. Books and copies are **soft-deleted** (`deleted_at`) and excluded from the catalog by an EF global query filter. *Decision A8.*
- **Indexes:**
  - `pg_trgm` GIN on `books.title`, `authors.last_name`, `authors.first_name`, and `books.isbn` (fast `ILIKE '%term%'`)
  - btree on `book_copies(book_id, status)`, `loans(borrower_id, borrowed_at desc)`, `loans(status, due_at)`, and every FK column
- **Keys.** `bigint GENERATED ALWAYS AS IDENTITY` is used for all keys: compact, fast, and readable in pgAdmin. Enumeration risk is mitigated by authorization checks on every resource. *(Alternative: UUIDv7. A9.)*
- **Deliverables in Phase 2:**
  - EF Core configurations and the initial migration
  - `database/schema.sql`, generated by `dotnet ef migrations script --idempotent` from the migrations (single source of truth) and runnable in pgAdmin
  - `database/seed.sql` plus the code seeder
  - `docs/erd.md`

## 10. REST API Endpoint Specification
Base: `/api/v1`. JSON throughout. Errors are `application/problem+json`. Auth uses `Authorization: Bearer <jwt>`.

| Method & path | Auth | Purpose | Success | Errors |
|---|---|---|---|---|
| POST `/auth/register` | Anonymous | Register a Member | 201 | 400, 409 (email taken) |
| POST `/auth/login` | Anonymous (rate-limited) | Returns `{accessToken, expiresAt, user}` | 200 | 400, 401 |
| GET `/auth/me` | Any | Current user profile | 200 | 401 |
| GET `/users?search=&role=&page=` | Staff | Find users (for assigning books) | 200 | 401, 403 |
| POST `/users` | Admin | Create a Librarian/Admin account | 201 | 400, 403, 409 |
| PATCH `/users/{id}` | Admin | Change role, activate or deactivate | 204 | 400, 403, 404 |
| GET `/books` | Any | **Search/filter/sort/paginate** (see §13) | 200 | 400 |
| GET `/books/{id}` | Any | Details + copies summary + `availableCopies` | 200 | 404 |
| POST `/books` | Staff | Create a title (+ optional initial copies) | 201 + Location | 400, 409 (ISBN) |
| PUT `/books/{id}` | Staff | Update a title | 204 | 400, 404, 409 |
| DELETE `/books/{id}` | Staff | Soft-delete (blocked if any copy is on loan) | 204 | 404, 409 |
| GET `/books/{id}/copies` | Staff | List copies | 200 | 404 |
| POST `/books/{id}/copies` | Staff | Add a physical copy (barcode, shelf) | 201 | 400, 404, 409 |
| PUT `/copies/{id}` | Staff | Move shelf, set Maintenance/Lost/Available | 204 | 400, 404, 409 (on loan) |
| DELETE `/copies/{id}` | Staff | Soft-delete a copy (not while on loan) | 204 | 404, 409 |
| GET/POST/PUT/DELETE `/authors`, `/publishers`, `/categories`, `/shelves` | GET: Any; write: Staff | Lookup management | 200/201/204 | 400, 404, 409 (in use) |
| POST `/loans/borrow` `{bookId}` | Member | Self-borrow: the system picks an available copy | 201 | 400, 404, 409 (unavailable / duplicate / limit) |
| POST `/loans` `{copyBarcode \| copyId, userId}` | Staff | Assign a specific copy to a user | 201 | 400, 404, 409 |
| POST `/loans/{id}/return` | Owner or Staff | Return; copy becomes Available | 200 | 403, 404, 409 (already returned) |
| GET `/loans/me?status=&page=` | Any | Personal history | 200 | 401 |
| GET `/loans?userId=&bookId=&status=&from=&to=&sort=&page=` | Staff | Full transaction history | 200 | 403 |
| GET `/loans/{id}` | Owner or Staff | Loan detail | 200 | 403, 404 |
| GET `/dashboard/summary` | Any (role-aware) | Member: active/overdue loans. Staff: totals, on loan, overdue, recent transactions | 200 | 401 |
| GET `/health/live`, `/health/ready` | Anonymous | Liveness/readiness for Docker | 200/503 | — |

Status-code conventions:
- 400 for validation errors (with an `errors` dictionary)
- 401 when unauthenticated; 403 when authenticated but forbidden
- 404 when the resource is not found. A non-owner reading another user's loan gets 404 rather than 403, to avoid leaking that it exists
- 409 for business-rule or concurrency conflicts
- 500 for unexpected errors (no stack trace in production)

## 11. Authentication & Authorization Design
- **Registration:** public, always creates the **Member** role. The client cannot choose a role. Admins create Librarian/Admin accounts. An Admin and a Librarian are seeded.
- **Passwords:**
  - BCrypt with work factor 12. Only the hash is stored.
  - Policy: at least 8 characters, with a letter and a digit (FluentValidation).
  - Login always returns the same generic "invalid credentials" message, so it does not reveal which emails exist.
  - The **ASP.NET Core rate limiter** is applied to `/auth/*`.
- **JWT:**
  - HS256 signed with a secret of 32+ bytes from configuration (env var, user-secrets locally; never committed).
  - Claims: `sub` (user id), `email`, `name`, `role`.
  - Lifetime 60 min. `iss`, `aud`, and `exp` are validated with ClockSkew of 1 min.
  - **No refresh tokens** in v1 (A10); the user logs in again on expiry.
  - Deactivated users are rejected at login.
- **Roles → policies:**
  - `RequireAdmin` = Admin
  - `RequireStaff` = Admin or Librarian ("Librarian / Administrator" in the requirements)
  - `RequireMember` = Member (self-borrow)
  - Admin inherits all Staff abilities and additionally manages user accounts (A4).
- **Resource-based checks** live in the Business layer (e.g. "a Member can return only their own loan"), using `ICurrentUser`. This means the rule is unit-testable and not just controller attributes.
- **Frontend:**
  - The token is held in memory and mirrored to `sessionStorage` so it survives a refresh. This is cleared on tab close, which limits the exposure window. The trade-off against httpOnly cookies is explained in A11.
  - Role-based navigation hides links only. **The API is the real enforcement point.**

## 12. Borrowing & Returning Business Rules
| # | Rule | Enforced in |
|---|---|---|
| BR-1 | Only a copy with status `Available` and no soft-delete can be borrowed | Service + conditional `UPDATE … WHERE status='Available'` |
| BR-2 | A copy can have at most one active loan | Partial unique index `ux_loans_active_copy` |
| BR-3 | A user cannot hold two active loans of the same title (*duplicate active borrowing*) | Service + `ux_loans_active_user_book` |
| BR-4 | Max **5** active loans per member (*proposal, A6*) | Service |
| BR-5 | Due date = borrowed_at + **14 days** (configurable `LoanPolicy`, A6) | Domain |
| BR-6 | Inactive users cannot borrow; a librarian cannot assign to an inactive user | Service |
| BR-7 | Self-borrow picks any available copy of the title (`FOR UPDATE SKIP LOCKED`); staff assign a **specific** copy by barcode | Repository |
| BR-8 | Borrow is **atomic**: claim copy → insert loan → commit in one DB transaction; any failure rolls back | Service + `IUnitOfWork` |
| BR-9 | Return only if the loan is `Active`; returning twice → 409 | Conditional `UPDATE loans … WHERE returned_at IS NULL` |
| BR-10 | Return sets `returned_at`, `returned_to_id`, status `Returned`, and sets the copy to `Available`, in one transaction | Service |
| BR-11 | Members return only **their own** loans (self-service return, A3); staff can return any loan | Service (resource auth) |
| BR-12 | Overdue = `Active AND due_at < now()`. This is **derived** in queries, not stored, so no background job is needed. The API exposes `Active`, `Overdue`, `Returned` | Query + DTO |
| BR-13 | A copy on loan cannot be moved to Maintenance/Lost or deleted, and its title cannot be deleted | Service → 409 |
| BR-14 | Loans are never deleted (complete history) | No delete endpoint + FK RESTRICT |
| BR-15 | Time comes from an injected `IClock` (UTC, `timestamptz`), which makes date rules deterministic in tests | Domain/Application |

**Concurrency strategy (why it is safe).** There are three layers of defense:
1. The business check gives a friendly error message.
2. The **atomic conditional update** means only one transaction can flip `Available → OnLoan`; the loser sees 0 rows affected and gets 409.
3. **Partial unique indexes** are the final guarantee. If anything slips through, the insert fails with Postgres error `23505`, which is mapped to 409.

*Alternatives considered:*
- **Optimistic concurrency** (`xmin` row version, retry on conflict): works, but needs retry logic.
- **Serializable isolation:** heavy, with frequent retries.
- **Application locks:** not safe across multiple API instances.

## 13. Advanced Search & Filtering Design
**Request (`GET /api/v1/books`):**
```
q=dune                      # free text: title OR author name OR ISBN (ILIKE, trigram-indexed)
title=…&author=…&isbn=…      # field-specific (each ANDed)
categoriesAny=1&categoriesAny=4      # OR  : book has at least one of these
categoriesAll=2&categoriesAll=3      # AND : book has every one of these  (e.g. Sci-Fi AND Fantasy)
categoriesExclude=7                  # NOT : book has none of these
statuses=Available&statuses=OnLoan   # OR  : book has ≥1 copy in any of these statuses
sort=title_asc|title_desc|author_last_asc|author_last_desc|author_full_asc|author_full_desc
page=1&pageSize=20                   # pageSize max 100
```

**Boolean semantics:** groups are combined with AND.
`text AND (any-of categoriesAny) AND (all-of categoriesAll) AND NOT (any-of categoriesExclude) AND (any-of statuses)`.
Empty groups are ignored. If a category appears in both an include list and `categoriesExclude`, the API returns 400 with a clear validation message.

**Implementation:**
- A `BookSearchCriteria` record (Application) is checked by a validator, then passed to `BookSearchQuery` (Infrastructure), which composes an `IQueryable` step by step.
- `categoriesAll` → `book.Categories.Count(c => ids.Contains(c.Id)) == ids.Count`
- `categoriesExclude` → `!book.Categories.Any(c => ids.Contains(c.Id))`
- `statuses` → `book.Copies.Any(c => statuses.Contains(c.Status))`
- Text matching uses `EF.Functions.ILike` with escaped wildcards. All values are parameterized, so there is **no SQL injection** risk.
- **Sorting** goes through a whitelisted enum mapped to expressions. A raw sort column string is never passed to SQL.
  - Author sorting uses the **primary author** (`author_order = 1`).
  - Last name: `last_name, first_name`. Full name: `first_name || ' ' || last_name`.
  - A deterministic tiebreaker (`title`, then `id`) keeps page boundaries stable.
- **Pagination:** offset/limit with `totalCount`. Response shape: `{ items, page, pageSize, totalCount, totalPages }`. *Alternative:* keyset pagination, which is faster for deep pages but cannot jump to page N. Offset is fine at library scale.
- **Projection:** results project straight to `BookSummaryDto` with `availableCopies` / `totalCopies` / `availabilityStatus` (derived), so there is no N+1 loading.
- **Frontend:** the filter panel mirrors these parameters exactly and keeps them in the URL. All filtering happens server-side (brief §4).

## 14. Unit & Integration Testing Strategy
| Level | Tooling | What is covered |
|---|---|---|
| **Unit** (`Library.UnitTests`) | xUnit, NSubstitute (mocks), Shouldly (assertions), fake `IClock` | `LoanService` (borrow available ✔, reject unavailable, reject duplicate active, enforce limit, inactive user, return ✔, reject double return, member cannot return another's loan); `LoanPolicy` due dates; `AuthService` (hash/verify, generic login failure); all validators; `BookSearchCriteria` validation |
| **Integration / API** (`Library.IntegrationTests`) | xUnit, `WebApplicationFactory<Program>`, **Testcontainers.PostgreSql** (real Postgres 17), Respawn (fast DB reset between tests) | Auth endpoints; 401/403 matrix per role; book and copy CRUD; search (each filter, AND/OR/NOT combinations, statuses, every sort, pagination edges); borrow/return endpoints; transaction history; dashboard |
| **Database** | same, plus direct `DbContext` | Migrations apply cleanly; unique, check, and FK constraints; partial indexes reject a duplicate active loan inserted directly; soft-delete filter |
| **Concurrency** | same | 20 parallel `POST /loans/borrow` on a title with 1 copy → exactly 1×201 and 19×409; DB holds exactly 1 active loan. A parallel staff-assign of one copy to 2 users gives the same result |
| **Frontend** | Vitest, React Testing Library, MSW | FilterPanel → correct query params; login form validation; QueryState loading/error/empty |
| **E2E** (Phase 11) | Playwright against the Docker stack | Login → search with filters → borrow → my loans → return; librarian creates a book and assigns it |

Mocked repositories are used **only** in unit tests. All integration tests hit real PostgreSQL. For a friend without the .NET SDK, a `test` Compose profile runs the whole suite in containers (see §15).

**Testing libraries note:** FluentAssertions ≥8 and Moq carry licensing/trust concerns, so Shouldly and NSubstitute are proposed (A12).

## 15. Docker Architecture
```
docker-compose.yml
  db        postgres:17-alpine     volume pgdata         healthcheck: pg_isready
  migrator  (backend Dockerfile, target=migrator)  one-shot: EF migration bundle + seed
            depends_on db (healthy)
  api       (backend Dockerfile, target=runtime, aspnet:8.0)  :8080  healthcheck /health/ready
            depends_on migrator (completed_successfully)
  web       (frontend Dockerfile: node:22 build → nginx:alpine) :3000, proxies /api → api:8080
            depends_on api (healthy)
  pgadmin   dpage/pgadmin4 (pinned) :5050  volume pgadmin-data, servers.json pre-registers "db"
profiles:
  test      tests: dotnet/sdk:8.0 runs `dotnet test` against a throwaway postgres (no host SDK needed)
  e2e       playwright: mcr.microsoft.com/playwright runs browser tests against web
```
- **Why a separate migrator** instead of migrating on API startup: if two API replicas start together, both would race to migrate. Running migrations is also a deployment step, not something the app should do at runtime. *Simpler alternative:* migrate at startup behind a config flag (A13).
- **Env vars:** `.env.example` (committed) lists `POSTGRES_USER/PASSWORD/DB`, `JWT__SECRET`, `JWT__ISSUER/AUDIENCE`, `PGADMIN_DEFAULT_EMAIL/PASSWORD`, and `SEED__ENABLED`. `.env` is gitignored.
- **Cross-platform:** official multi-arch images (Apple Silicon, Intel, Windows/WSL2); `.gitattributes` forces LF in `*.sh`/Dockerfiles; no host bind mounts for code; documented commands work in both PowerShell and zsh.
- **Commands (documented in the README):**
  - `cp .env.example .env` (on Windows: `copy`)
  - `docker compose up -d --build`
  - `docker compose --profile test run --rm tests`
  - `docker compose --profile e2e run --rm e2e`

## 16. README Outline
1. Project overview
2. Functional features
3. Technology stack & rationale
4. System architecture overview (+ Mermaid diagram)
5. Project folder structure
6. Database design overview
7. ERD (Mermaid)
8. Installation on macOS (and Windows notes)
9. Local development (backend, frontend, user-secrets)
10. Docker setup (exact commands)
11. Environment configuration (`.env` reference table)
12. Database migrations (add/apply/script/bundle)
13. Seed data
14. API documentation (Swagger URL + `docs/api.md`)
15. Testing (unit, integration, concurrency, frontend, E2E; host and Docker)
16. Example test accounts (admin@library.local / librarian@… / member@…, **dev-only passwords**)
17. Assumptions & design decisions (from §18), plus troubleshooting

Supporting docs: `docs/architecture.md`, `docs/erd.md`, `docs/api.md`, `database/schema.sql`, `database/seed.sql`, and one `docs/phase-NN-*.md` learning log per phase.

## 17. Potential Risks & Technical Challenges
| Risk | Impact | Mitigation |
|---|---|---|
| .NET 8 / EF Core 8 past end of support (Nov 2026) | No security patches | Keep it per your mandate; document a .NET 10 upgrade path |
| Concurrent borrows of the last copy | Double lending | Conditional update + partial unique indexes + concurrency tests |
| `categoriesAll` / author sorting SQL performance | Slow search as data grows | Trigram + FK indexes; inspect `EXPLAIN ANALYZE` in pgAdmin during Phase 6 |
| Testcontainers needs Docker; nested Docker on Windows | Tests fail on a friend's machine | `test` Compose profile with a plain Postgres service; integration tests accept a `TEST_DB_CONNECTION` override |
| JWT stored in the browser | XSS token theft | Short lifetime, sessionStorage, strict CSP header in nginx, React auto-escaping |
| Local toolchain (Node 16, no .NET 8 SDK, old Compose) | Builds fail | Upgrade before Phase 3; `global.json` and `.nvmrc` pins |
| Path with a space ("Libray Management System") | Occasional tool/mount issues | Optional rename (A14) |
| Scope size (12 phases) | Fatigue, drift | Strict phase gates; a checklist update each phase |
| Library licensing changes (AutoMapper, FluentAssertions, Moq) | Licensing issues | Choose permissive alternatives (A5, A12) |

## 18. Assumptions Requiring Your Approval
| # | Assumption / proposal | Recommendation |
|---|---|---|
| **A1** | Books may have **multiple authors** (`book_authors`). Sorting uses the **primary author** (order 1) | Approve |
| **A2** | Books may have **multiple categories**; "tags" = categories (no separate tag entity) | Approve |
| **A3** | Members can **self-return** their own loans immediately (kiosk-style); staff can process any return | Approve |
| **A4** | Three roles: **Admin** (staff powers + user management), **Librarian** (staff powers), **Member**. Public registration creates Members only | Approve |
| **A5** | Object mapping via **hand-written mapping extensions** (not AutoMapper/Mapster) | Approve (Mapster is the fallback) |
| **A6** | Loan period **14 days**, max **5** active loans per member, Overdue derived, **no fines** | Approve or adjust the numbers |
| **A7** | One `loans` row records both the borrow and return transaction | Approve |
| **A8** | Books and copies are **soft-deleted**; loans are never deleted | Approve |
| **A9** | `bigint identity` primary keys | Approve |
| **A10** | Access token only, **no refresh tokens** in v1 | Approve |
| **A11** | Token in memory + sessionStorage (rather than httpOnly cookie + CSRF) | Approve |
| **A12** | Test libraries: xUnit + NSubstitute + Shouldly + Testcontainers + Respawn; Vitest/RTL/MSW; Playwright | Approve |
| **A13** | Separate one-shot **migrator** container in Compose | Approve |
| **A14** | Optionally rename the project folder to `library-management-system` | Your call |
| **A15** | Toolchain: install **.NET 8 SDK**, **Node 22 LTS**, update **Docker Desktop**; Postgres image **17**; React 19 + MUI 7 | Approve |
| **A16** | Availability filter semantics: a title matches a status if **≥1 of its copies** has that status | Approve |
| **A17** | Catalog endpoints require login (no anonymous browsing) | Approve, or make GET `/books` public |

## 19. Requirement Coverage Verification
Every item in `docs/requirements.md` maps to the plan as follows:
- **§1 Auth & roles** → FR-01..04
- **§2 Inventory** (all 8 fields, CRUD, availability, shelves) → FR-05..08, FR-24
- **§3 Search, pagination, multi-select boolean filters, exclusion, A–Z/Z–A title and author last/full sorting** → FR-09..14, §13
- **§4 Borrow/return** → FR-15..20, §12
- **§5 History** (user, book, dates, status) → FR-21..22
- **Three-tier, SoC, SOLID, DI, exceptions, logging** → TR-03..09
- **Unit + integration tests + Docker for macOS/Windows** → TR-19..23
- **.NET 8 Web API with REST, validation, auth, error handling, mapping, Repository** → TR-01..15
- **React TS with responsive layout, navigation, form validation, error handling, state management** → TR-16..18, §7
- **PostgreSQL + pgAdmin 4, schema, ERD, creation script** → §8–9, §15
- **README items + architecture diagram** → §5, §16

All of the brief's additions are also covered: copies, roles table, dashboard, health checks, concurrency tests, and E2E.

## 20. Implementation Roadmap
| Phase | Deliverable | Gate |
|---|---|---|
| 1 | This document (`docs/phase-01-architecture.md`) | **← you are here: approve or adjust A1–A17** |
| 2 | Domain entities, EF configurations, initial migration, `schema.sql`, `seed.sql`, `docs/erd.md` | Migration applies to Postgres; schema visible in pgAdmin |
| 3 | Solution scaffold, DI, Serilog, exception handler, Swagger, health checks, `global.json`, `.gitignore`, git init | `dotnet build` + API runs, `/health/ready` is 200 |
| 4 | Register/login/me, BCrypt, JWT, policies, rate limiting, user admin | Auth unit + integration tests green |
| 5 | Book/copy/lookup CRUD, shelves, soft delete | CRUD integration tests green |
| 6 | Search, filters (AND/OR/NOT), status filter, sorting, pagination | Filter/sort/paging integration tests green |
| 7 | Borrow (self + assign), return, concurrency safeguards | Business-rule unit tests + concurrency integration test green |
| 8 | Transaction history (staff + personal), dashboard summary | History integration tests green |
| 9 | React app: auth, role-based nav, dashboard, catalog + filters, details, borrow/return, my loans, inventory, assign/returns, history | `npm run build`, Vitest green, manual walkthrough |
| 10 | Test-suite hardening: coverage gaps, DB constraint tests, frontend tests | All suites green, coverage report |
| 11 | Dockerfiles, compose (db/migrator/api/web/pgadmin), health checks, `.env.example`, test and e2e profiles, Playwright E2E | `docker compose up` works from clean; test + e2e profiles exit 0 |
| 12 | Final README (17 sections), architecture/API docs, full code review and fixes | Checklist §2/§3 fully ticked |

Every phase follows your 10-step routine: objective → design decisions → files → implement → build/run → tests → fix → docs → what you learned → how it connects. I pause for approval after each one.
