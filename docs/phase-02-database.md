# Phase 2: Database Schema & ERD

**Status:** complete. Builds on the design approved in [Phase 1](phase-01-architecture.md), with assumptions A1–A17 approved.

## 1. Objective
Turn the approved data model into a real, enforced PostgreSQL schema. That means domain entities, an EF Core 8 mapping, a migration, a generated SQL creation script, seed data and an ERD. The database must guarantee integrity on its own, especially for **concurrent borrowing** and **duplicate active loans**.

## 2. Files created

| Path | Layer | Purpose |
|---|---|---|
| `backend/global.json` | — | Pins the .NET **8** SDK (8.0.4xx), so the newer .NET 9 SDK on the machine is never used by accident |
| `backend/Directory.Build.props` | — | Shared settings: `net8.0`, nullable, analyzers, **warnings as errors** |
| `backend/Directory.Packages.props` | — | **Central Package Management**: every NuGet version declared once |
| `backend/.config/dotnet-tools.json` | — | Local `dotnet-ef` 8.0.34 tool (`dotnet tool restore`) |
| `backend/src/Library.Domain/**` | Business (core) | Entities: `Role`, `User`, `Author`, `Publisher`, `Category`, `Shelf`, `Book`, `BookAuthor`, `BookCopy`, `Loan`, plus `IsbnRules` and `DomainException` |
| `backend/src/Library.Infrastructure/Persistence/**` | Data Access | `LibraryDbContext`, one `IEntityTypeConfiguration` per entity, `AuditableEntityInterceptor`, design-time factory, `Migrations/` |
| `database/schema.sql` | — | Idempotent creation script, **generated** from the migrations |
| `database/seed.sql` | — | Idempotent demo data: 4 users, 23 titles, 29 copies, 5 loans |
| `database/tests/verify-constraints.sql` | — | 12 self-checking integrity tests (rolled back) |
| `docs/erd.md` | — | Mermaid ERD, relationships, constraints and index catalogue |
| `.gitignore`, `.gitattributes`, `.editorconfig` | — | Repo hygiene: no secrets or build output committed; LF line endings for Windows/Docker |

Only `Library.Domain` and `Library.Infrastructure` exist so far. `Library.Application`, `Library.Api` and the test projects are added in Phase 3, as planned.

## 3. Design decisions (and why)

### 3.1 The EF Core model is the single source of truth
The schema is described once, in C# configuration classes. Two artifacts are generated from it:
- **Migrations** apply schema changes step by step in every environment (local, Docker, tests).
- **`schema.sql`** is the human-readable creation script, also usable from pgAdmin.

*Alternative:* a hand-written SQL script as the source, with EF in "database-first" mode. The trade-off is that you then keep two descriptions in sync by hand. Here the model can't drift from the script.

### 3.2 Title vs. physical copy
`books` describes *what* the item is (ISBN, title, authors). `book_copies` describes *the actual object on the shelf* (barcode, shelf, status). Availability is computed from the copies (e.g. "2 of 3 available"), never stored on the title, so it can't go stale.

### 3.3 Concurrency: let the database be the referee
Two users clicking "Borrow" on the last copy at the same moment would both pass an `if (copy.Status == Available)` check in C#. So the guarantee lives in PostgreSQL:
- `ux_loans_active_copy`, a **partial unique index** (`UNIQUE (copy_id) WHERE returned_at IS NULL`), means only one open loan per copy can ever exist. Returned loans are excluded, so history is unlimited.
- `ux_loans_active_borrower_book` prevents *duplicate active borrowing* of the same title by the same user.
- To make that second index possible, `loans.book_id` is **denormalized**. A **composite FK** `(copy_id, book_id) → book_copies(id, book_id)` then guarantees it can never be wrong. This is a useful pattern: controlled denormalization, protected by a constraint.

Phase 7 adds the application-level parts: an atomic conditional `UPDATE`, and mapping PostgreSQL error `23505` to HTTP 409.

### 3.4 Soft delete, so history survives
The requirements say to remove books, and also to keep a complete history. Hard-deleting a book would orphan or delete its loans. So books and copies get `deleted_at`:
- An EF **global query filter** hides deleted rows everywhere automatically.
- Every FK from `loans` is `ON DELETE RESTRICT`.
- ISBN and barcode uniqueness only applies to non-deleted rows (`WHERE deleted_at IS NULL`), so a withdrawn title can be re-catalogued later.

### 3.5 Other choices
| Choice | Reason | Alternative / trade-off |
|---|---|---|
| `citext` for email, publisher and category names | `Ann@x.com` = `ann@x.com`, so the unique index really prevents duplicates | `lower(email)` functional index (more code everywhere) |
| `pg_trgm` GIN indexes | Make `ILIKE '%term%'` searches index-backed | Full-text search (`tsvector`): better for prose, worse for partial ISBNs and names |
| Enums stored as **text** + CHECK | Readable in pgAdmin; reordering the C# enum can't corrupt data | Integer enums (smaller, but opaque) |
| snake_case naming (`EFCore.NamingConventions`) | Idiomatic PostgreSQL; no quoting needed in pgAdmin | PascalCase with quoted identifiers |
| `GENERATED BY DEFAULT AS IDENTITY` (`bigint`) | EF Core default; lets seeds and tests insert explicit ids if ever needed | `ALWAYS` is slightly stricter. *(Refines the Phase 1 doc, which said ALWAYS.)* |
| Roles inserted by the **migration** (`HasData`) | Reference data must be identical in every environment | Seeding roles separately risks a DB with no roles |
| Demo data in **`seed.sql`**, matched by natural keys | Re-runnable, independent of generated ids, readable | EF `HasData` (would bake demo data into every production migration) |
| `TimeProvider` (built into .NET 8) for audit timestamps | Tests can freeze time | A custom `IClock` interface. *(Replaces the `IClock` named in Phase 1.)* |
| `AuditableEntityInterceptor` | `created_at`/`updated_at` set in one place (DRY) | Setting timestamps in every service |
| `DateOnly acquired_on` | It's a calendar date, not an instant | `timestamptz` |
| ISBN normalized (digits only) + checksum validated in the domain + CHECK in the DB | `978-0-441-17271-9` and `9780441172719` are the same book | Storing raw input (duplicates slip past UNIQUE) |
| Central Package Management + warnings-as-errors | One place for versions; code quality enforced by the build | Per-project versions (drift) |

### 3.6 Bugs found and fixed during this phase (worth knowing)
1. **EF merged indexes declared on the same column.** `HasIndex(b => b.Isbn)` twice (unique B-tree + trigram GIN) produced *one* `UNIQUE … USING gin` index, which PostgreSQL rejects. The fix is the **named** overload `HasIndex(expr, "name")`.
2. **The naming-convention plugin renamed those indexes back to the same name**, so one silently disappeared. The fix is an explicit `.HasDatabaseName(...)`. *Lesson: always read the generated SQL; don't trust the model blindly.*
3. **Analyzers flagged EF-generated migration code.** The fix is to mark `**/Migrations/*.cs` as `generated_code = true` in `.editorconfig`.
4. **Locale.** This Mac uses a Thai locale, so dates print in the Buddhist calendar (2566 = 2023). The API will format with the invariant culture (Phase 3).

## 4. How it was verified
| Check | Result |
|---|---|
| `dotnet build` (warnings as errors) | ✅ 0 warnings |
| `dotnet ef database update` on local PostgreSQL 15 | ✅ 11 tables + migration history, 3 roles |
| `seed.sql` run **twice** | ✅ identical row counts (idempotent) |
| `database/tests/verify-constraints.sql` | ✅ 12/12 PASS |
| EF smoke query (scratch app): *SciFi AND Fantasy*, *Fantasy NOT Children* sorted by author last name, overdue detection, case-insensitive email | ✅ |

## 5. Commands
```bash
# from /backend
dotnet tool restore                                   # installs dotnet-ef 8.0.34 locally
P=src/Library.Infrastructure
dotnet ef database update --project $P --startup-project $P
dotnet ef migrations add <Name> --project $P --startup-project $P --output-dir Persistence/Migrations
dotnet ef migrations script --idempotent --project $P --startup-project $P -o ../database/schema.sql

# from the repo root
psql -h localhost -U postgres -d library-management-system -f database/seed.sql
psql -h localhost -U postgres -d library-management-system -f database/tests/verify-constraints.sql
```
The connection string defaults to `Host=localhost;Database=library-management-system;Username=postgres`. Override it with the `LIBRARY_DB_CONNECTION` environment variable.

## 6. What you learned
- How to model the **title vs. physical copy** relationship, and why availability should be *derived*, not stored.
- **Partial unique indexes** as a concurrency-safe business rule.
- **Composite foreign keys** to protect intentional denormalization.
- **Soft delete + global query filters** to reconcile "delete" with "complete history".
- `citext`, `pg_trgm`, CHECK constraints: PostgreSQL features that move integrity into the database.
- EF Core: Fluent configuration, backing-field collections, many-to-many with or without a join entity, `HasData`, interceptors, design-time factories, and how to *inspect* generated SQL.

## 7. How this connects
- **From Phase 1:** implements the entity list, the ERD (§9) and business rules BR-2, BR-3, BR-12, BR-14 at the database level.
- **To Phase 3:** `LibraryDbContextOptions.Configure(...)` is reused by the API's DI registration, and the Application layer will define repository interfaces implemented on top of this `DbContext`.
- **To Phase 7:** the partial unique indexes become the last line of defense behind the borrowing service, and the concurrency test in Phase 10 proves it.
