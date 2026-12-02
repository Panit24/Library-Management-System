# Architecture

## 1. High-level view

![Solution architecture](architecture-diagram.png)

The PNG is rendered from [architecture-diagram.html](architecture-diagram.html) with headless Chromium (Playwright): open the HTML in a browser to edit or re-export it.

```mermaid
flowchart LR
  subgraph Client["Browser"]
    SPA["React 19 + TypeScript SPA<br/>MUI · React Router · TanStack Query · Axios"]
  end

  subgraph Docker["Docker Compose"]
    NGINX["web · nginx<br/>static files + /api reverse proxy<br/>security headers (CSP)"]
    subgraph API["api · ASP.NET Core 8 (modular monolith)"]
      direction TB
      P["PRESENTATION<br/>Controllers · JWT bearer · RBAC policies · rate limiter<br/>Exception handler → ProblemDetails · Serilog · Swagger · health checks"]
      B["BUSINESS<br/>Application services · FluentValidation · DTOs<br/>Domain entities & invariants<br/>modules: Identity · Catalog · Circulation"]
      D["DATA ACCESS<br/>EF Core 8 + Npgsql · repositories · unit of work<br/>row locks · constraint translation · BCrypt · JWT issuing"]
      P --> B --> D
    end
    MIG["migrator (one-shot)<br/>EF migrations + seed"]
    DB[("PostgreSQL 17<br/>constraints · partial unique indexes<br/>pg_trgm · citext")]
    PGA["pgAdmin 4"]
  end

  SPA -- "HTTPS · JSON · Bearer JWT" --> NGINX
  NGINX -- "/api/*" --> P
  D -- "parameterized SQL" --> DB
  MIG --> DB
  PGA --> DB
```

## 2. Three tiers, four projects

| Tier | Project | Depends on | Contains |
|---|---|---|---|
| **Presentation** | `frontend/` (React SPA) | the API over HTTP | Pages, forms, client-side validation (UX only), server-state cache |
| **Presentation** | `Library.Api` | Application, Infrastructure (composition root only) | Controllers, authentication/authorization, ProblemDetails, logging, Swagger, health checks |
| **Business** | `Library.Application` | Domain | Use-case services, validators, DTOs, **ports** (interfaces) such as `IBookRepository`, `IUnitOfWork`, `ICurrentUser` |
| **Business** | `Library.Domain` | *nothing* | Entities with invariants (`Book`, `BookCopy`, `Loan`, `User`…), ISBN rules, domain exceptions |
| **Data access** | `Library.Infrastructure` | Application, Domain | EF Core `DbContext`, configurations, migrations, repositories, BCrypt, JWT, migrator |

**Dependency rule:** arrows point *inwards*. Domain knows nothing. Application knows Domain. Infrastructure implements Application's interfaces (dependency inversion). Only `Library.Api` sees everything, because it wires the implementations together in `Program.cs`.

**Modules (vertical slices):** each tier is organized into **Identity** (users, roles, auth), **Catalog** (books, copies, authors, publishers, categories, shelves, search) and **Circulation** (loans, history, dashboard). Modules talk through application services, so one could later be extracted into its own service.

## 3. Request flow: borrowing a book

```mermaid
sequenceDiagram
  autonumber
  participant UI as React (BookDetailsPage)
  participant NG as nginx
  participant MW as Middleware
  participant C as LoansController
  participant S as LoanService
  participant R as LoanRepository
  participant DB as PostgreSQL
  UI->>NG: POST /api/v1/loans/borrow {bookId} + Bearer JWT
  NG->>MW: proxy (X-Forwarded-For)
  MW->>MW: correlation id · request log · JWT validation · RequireMember policy
  MW->>C: model binding
  C->>S: BorrowAsync(request)
  S->>S: FluentValidation
  S->>R: BEGIN; lock user row (FOR UPDATE)
  S->>R: active-loan count < limit? same title already held?
  S->>R: claim copy: SELECT … status='Available' … FOR UPDATE SKIP LOCKED
  R->>DB: parameterized SQL
  S->>S: Loan.Open(copy) → copy.MarkOnLoan() (domain invariant)
  S->>R: SaveChanges + COMMIT (partial unique indexes = final guard)
  S-->>C: LoanDto (projection)
  C-->>UI: 201 Created · JSON
  Note over UI: TanStack Query invalidates books/loans/dashboard caches
  Note over MW,C: Any exception → GlobalExceptionHandler → 400/401/403/404/409 ProblemDetails
```

## 4. Key architectural decisions

| # | Decision | Rationale | Trade-off / alternative |
|---|---|---|---|
| 1 | **Modular monolith** in three tiers | One deployable, ACID transactions across modules (borrowing touches users, copies, loans), simple operations | Microservices: independent scaling at the cost of distributed transactions; not justified here |
| 2 | **Services + Repository** (repositories only for aggregates; one generic repository for lookups; query services for read models) | Business rules testable without a database; persistence details (locks, projections) encapsulated | A generic repository for everything (hides EF's power); CQRS/MediatR (more ceremony) |
| 3 | **Rich domain entities** (private setters, guard methods) | Invariants like "a copy on loan cannot be deleted" live in one place | Anemic entities + rules scattered across services |
| 4 | **Title vs physical copy**; availability *derived* | A library owns several copies; derived values can't go stale | A status column on the title (drifts out of sync) |
| 5 | **Database-enforced integrity:** partial unique indexes, composite FK, CHECKs, `RESTRICT`, soft delete | Correct even under concurrency or application bugs | Application-only checks (race conditions) |
| 6 | **Pessimistic row locks** (`FOR UPDATE [SKIP LOCKED]`) with a fixed lock order | Exactly one winner for the last copy, no deadlocks, clean 409s | Optimistic concurrency + retries; SERIALIZABLE isolation |
| 7 | **JWT (HS256) + BCrypt + policy-based RBAC + fallback policy** | Stateless API, secure by default, per-capability policies | Cookie sessions + CSRF; refresh tokens (not required here) |
| 8 | **RFC 7807 ProblemDetails** from one exception handler | One error shape for every client; no leaks in production | Ad-hoc error JSON per controller |
| 9 | **Structured logging + correlation IDs** | Every log line of a request can be found from an ID shown to the user | Plain text logs |
| 10 | **Server-side search** with explicit ICU collation | Correct, injection-safe, consistent A–Z order in every environment | Filtering in the browser (doesn't scale, duplicates logic) |
| 11 | **SPA state split:** TanStack Query (server), Context (session), URL (filters), RHF (forms) | Each kind of state in the tool built for it; no global store needed | Redux for everything |
| 12 | **Docker:** one-shot migrator, health-gated start-up, nginx same-origin proxy | Safe deployments, no CORS, real client IPs for rate limiting | Migrate on startup; cross-origin API |

## 5. Cross-cutting concerns

| Concern | Where |
|---|---|
| Validation | FluentValidation in Application (authoritative) · Zod in the React forms (UX) · DB CHECK constraints (last line) |
| Errors | Domain/Application exceptions → `GlobalExceptionHandler` → ProblemDetails · `ApiError` + `QueryState` in the UI |
| Logging | Serilog: console + rolling compact-JSON file, request logging, `CorrelationId` on every event |
| Security | JWT validation, RBAC policies, resource checks via `ICurrentUser`, rate limiting, BCrypt, CSP headers, secrets via environment |
| Time | `TimeProvider` (fakeable) for due dates, overdue status, token expiry, audit timestamps |
| Auditing | `AuditableEntityInterceptor` sets `created_at` / `updated_at`; loans record who issued and who received |

Detailed rationale per area is in the phase logs: [database](phase-02-database.md) · [infrastructure](phase-03-backend-infrastructure.md) · [auth](phase-04-authentication.md) · [inventory](phase-05-inventory.md) · [search](phase-06-search.md) · [borrowing](phase-07-borrowing.md) · [history](phase-08-history.md) · [frontend](phase-09-frontend.md) · [testing](testing.md) · [Docker](phase-11-docker.md).
