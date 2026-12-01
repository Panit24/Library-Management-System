# Testing Strategy

Testing is layered like a pyramid: many fast, isolated tests at the bottom, and fewer, slower, more realistic ones at the top. Every layer exists for a reason, and **no integration test uses a mocked database**.

```mermaid
flowchart TB
  E2E["E2E: Playwright, real browser + full Docker stack<br/>(Phase 11)"]
  API["API / integration: xUnit + WebApplicationFactory + REAL PostgreSQL<br/>auth · RBAC · CRUD · search · borrow/return · history · concurrency"]
  DB["Database: xUnit + raw SQL against PostgreSQL<br/>constraints · partial unique indexes · seed script"]
  UNIT["Unit: xUnit + NSubstitute (backend) · Vitest + Testing Library (frontend)<br/>domain rules · services · validators · components"]
  E2E --> API --> DB --> UNIT
```

## 1. Suites
| Suite | Project | Count | Tools | What it proves |
|---|---|---|---|---|
| Backend unit | `backend/tests/Library.UnitTests` | 96 | xUnit, Shouldly, NSubstitute, FakeTimeProvider | Domain state machines (copy, loan, book), ISBN rules, `AuthService` / `LoanService` / `HistoryService` rules with faked repositories, all validators, exception → HTTP mapping, BCrypt and JWT |
| Backend integration / API | `backend/tests/Library.IntegrationTests` | 125 | xUnit, `WebApplicationFactory`, Testcontainers PostgreSQL | The real HTTP pipeline + real PostgreSQL. See the table below |
| Frontend unit / component | `frontend/src/**/*.test.ts(x)` | 28 | Vitest, Testing Library, user-event, jsdom | URL ⇄ filter mapping, `ApiError`, filter panel boolean logic, route guards, login form, catalog → API parameters, role-based actions on book details |
| End-to-end | `frontend/e2e` | 10 | Playwright | User journeys in a real browser against the Docker stack |

### Integration test coverage by requirement
| Area | Test class |
|---|---|
| Pipeline: health, ProblemDetails, correlation ID, Swagger | `Pipeline/*` |
| Authentication (register, login, tokens) | `Auth/AuthenticationTests` |
| Authorization matrix (401/403 per role, admin rules) | `Auth/AuthorizationTests` |
| Book and copy CRUD, validation, conflicts, soft delete | `Catalog/BookInventoryTests` |
| Reference data CRUD | `Catalog/LookupTests`, `Catalog/LookupCrudTests` |
| Search, AND/OR/NOT filters, statuses, 6 sort orders, pagination, injection input | `Catalog/BookSearchTests` |
| Borrowing and returning rules | `Circulation/BorrowReturnTests` |
| **Concurrent borrowing** (20 parallel borrowers → exactly 1 loan, etc.) | `Circulation/ConcurrentBorrowingTests` |
| Transaction history, personal history, dashboard | `Circulation/TransactionHistoryTests` |
| PostgreSQL persistence and **constraints** (partial unique indexes, composite FK, CHECKs, RESTRICT, citext, deferrable) | `Database/DatabaseConstraintTests` |
| Migrations applied; reference roles | `Database/MigrationTests` |
| `database/seed.sql` works, is idempotent, and its demo accounts can sign in | `Database/SeedScriptTests` |
| Code-review regressions: copy edit vs borrow race, immediate token revocation, separator-only search, placeholder JWT key | `Review/CodeReviewRegressionTests` |

## 2. Coverage (Phase 10)
| Scope | Lines | Branches | Methods / functions |
|---|---|---|---|
| Backend (all 4 projects; migrations excluded) | **94.8 %** | 83.8 % | 92.8 % |
| Frontend unit/component (pages covered further by E2E) | 44.5 % | 72.4 % | 38.2 % |

Coverage is a *flashlight, not a target*. It was used to find untested areas (lookup update/delete paths, the corrupted-hash branch, the seed script), not to chase 100%. The remaining uncovered backend lines are exception-constructor overloads and the `dotnet ef` design-time factory.

## 3. Running the tests
### Backend
```bash
cd backend
dotnet test                                   # everything; integration tests start postgres:17 via Testcontainers (Docker must run)

# Without Docker: use any PostgreSQL server; each run creates and drops its own database
TEST_DB_CONNECTION="Host=localhost;Database=postgres;Username=postgres" dotnet test

# Only one suite / one area
dotnet test tests/Library.UnitTests
dotnet test tests/Library.IntegrationTests --filter "FullyQualifiedName~Concurrent"

# Coverage report (HTML in ./coverage-report)
dotnet tool restore
dotnet test --settings coverage.runsettings --collect:"XPlat Code Coverage" --results-directory ./TestResults
dotnet reportgenerator -reports:"./TestResults/**/coverage.cobertura.xml" -targetdir:./coverage-report -reporttypes:"Html;TextSummary"
```
### Frontend
```bash
cd frontend
npm test                 # Vitest
npm run test:coverage    # + coverage report in frontend/coverage
npm run lint && npm run typecheck
```
### In Docker (no local .NET or Node needed): see Phase 11 and the README.

## 4. Conventions
- **Names describe behaviour:** `Twenty_members_race_for_the_last_copy_and_exactly_one_wins`.
- **Arrange / Act / Assert** with blank lines between the parts.
- **Integration tests create their own data through the API** (`CatalogBuilder`, `ApiFixture.CreateUserAsync`) with unique names. They never depend on each other or on seed data, so they can run in any order on a shared database.
- **Time** is injected (`TimeProvider`); unit tests use `FakeTimeProvider`. Integration tests "time-travel" by moving dates in SQL (e.g. to make a loan overdue).
- **Faster crypto in tests:** BCrypt work factor 4 (production 12), set through configuration exactly like production overrides.
- **Mocks only at boundaries:** repositories, clock and current user in unit tests; never the database in integration tests.

## 5. Bugs these tests caught during development
| Bug | Found by |
|---|---|
| EF merged two indexes on `isbn` into an invalid `UNIQUE … USING gin` | Reading the generated SQL (Phase 2) |
| Swapping author order broke a non-deferrable unique constraint | `Update_swaps_author_order…` (Phase 5) |
| `seed.sql` failed after the constraint became deferrable (`ON CONFLICT` can't use deferrable arbiters); Docker seeding would have broken | `SeedScriptTests` (Phase 10) |
| The next user signed in on the previous user's page after sign-out | Browser walkthrough + `RequireAuth` regression test (Phase 9) |
| Duplicate query keys bind their first value in ASP.NET Core | Pagination search test (Phase 6) |
