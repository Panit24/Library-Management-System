# Phase 10: Unit Tests & Integration Tests

**Status:** complete. The full strategy, how to run everything, and coverage figures are in **[testing.md](testing.md)**.

## 1. Objective
Tests were written in every phase. This phase **measures** them, **fills the gaps**, and adds the remaining required categories (database integration tests in xUnit, seed-script verification). The goal is that every functional requirement is covered by an automated test.

## 2. What was added
| Addition | Why |
|---|---|
| `coverage.runsettings` + ReportGenerator (local dotnet tool) | Line, branch and method coverage across all backend projects, excluding generated migrations |
| `Database/DatabaseConstraintTests` (12 tests) | xUnit version of `verify-constraints.sql`: the **database itself** rejects double loans, mismatched book/copy, inconsistent loan states, deleting users with history, bad statuses/ISBNs, case-variant duplicate emails, and duplicate author positions (checked at COMMIT because it's deferrable) |
| `Database/SeedScriptTests` | Runs `database/seed.sql` twice on a fresh database (idempotency), checks counts, signs in with the demo accounts, and runs an AND-filter search over the seeded data |
| `Catalog/LookupCrudTests` | Remaining CRUD paths: publisher lifecycle, in-use author → 409, category rename/slug validation, 404s for unknown ids, single user read, role promotion |
| `Infrastructure/SecurityTests` | BCrypt (salted, case-sensitive, corrupted hash → false), JWT (claims, expiry, wrong key rejected) |
| `Domain/EntityRulesTests`, `Application/ValidatorTests` | Entity normalization, role mapping, category reconciliation; validators for books, assign, history dates, user updates, copy status, slugs |
| Frontend `CatalogPage` / `BookDetailsPage` tests + `@vitest/coverage-v8` | URL filters reach the API unchanged; sort resets paging; empty state; member borrow (success, 409 reason, disabled when unavailable); staff-only actions |

## 3. A real bug found
`SeedScriptTests` failed with `55000: ON CONFLICT does not support deferrable unique constraints as arbiters`. Phase 5 made `ux_book_authors_book_order` **deferrable**. A bare `ON CONFLICT DO NOTHING` considers *every* unique constraint a potential arbiter, so the `book_authors` insert in `seed.sql` had been failing since then. It went unnoticed because the local database had been seeded earlier. **Docker seeding in Phase 11 would have failed.**
**Fix:** name the conflict target explicitly (`ON CONFLICT (book_id, author_id) DO NOTHING`, i.e. the primary key).
*Lesson:* scripts are code. If something runs in deployment, it needs a test.

## 4. Results
| Suite | Tests | Result |
|---|---|---|
| Backend unit | 96 | ✅ |
| Backend integration (real PostgreSQL) | 119 | ✅ |
| Frontend unit/component | 28 | ✅ |
| Backend coverage | lines 94.8 %, branches 83.8 %, methods 92.8 % | |
| Frontend coverage | statements 44.5 % (pages also covered by E2E in Phase 11) | |

## 5. What you learned
- The test pyramid, and what each layer can and can't prove.
- Using coverage to find gaps rather than as a goal.
- Testing the database as a component (constraints, deferrable checks, idempotent scripts).
- Isolation strategies for shared test databases (unique data per test vs. resetting).
- Why deployment scripts need tests too.

## 6. How this connects
- **Phases 2–9:** each phase's rules now have automated proof, mapped in [testing.md](testing.md).
- **To Phase 11:** the same suites run inside Docker (Compose test profile), and Playwright E2E tests cover the UI pages end to end.
