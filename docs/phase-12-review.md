# Phase 12: Final Documentation & Code Review

**Status:** complete

## 1. Objective
Finish the deliverables and review the whole system with fresh eyes:
- a complete README (all 17 required sections) plus architecture and API documentation;
- an independent code review, with every confirmed issue fixed and covered by a regression test.

## 2. Documentation delivered
| Deliverable | Location |
|---|---|
| README: overview, features, stack & rationale, architecture, folder structure, database, ERD, installation (macOS/Windows), local dev, Docker, environment, migrations, seed, API, testing, test accounts, assumptions, troubleshooting | [README.md](../README.md) |
| High-level architecture diagram, layers, request data flow, key decisions | [architecture.md](architecture.md) |
| API documentation (also live in Swagger UI) | [api.md](api.md) |
| Database ERD + constraints + indexes | [erd.md](erd.md) |
| Database creation SQL script (generated from migrations) | [../database/schema.sql](../database/schema.sql) |
| Testing strategy | [testing.md](testing.md) |
| Learning log for every phase | `docs/phase-01` … `phase-12` |

## 3. Code review
### Method
A **separate reviewer agent** read the code **without** my notes or conclusions, so its view wasn't anchored on mine. It was asked to look for:
- correctness bugs (borrowing, search, inventory);
- security gaps (authorization, injection, secrets, JWT, error leaks, proxy configuration);
- concurrency issues;
- duplicated logic in the frontend;
- Docker problems on macOS and Windows.

Each finding had to include a file and line, a concrete failure scenario, and evidence from the code. I then **re-verified every finding myself** before changing anything.

### Findings and outcomes
| # | Severity | Finding | Fix | Regression test |
|---|---|---|---|---|
| 1 | **High** | Staff copy edits, copy deletes and book deletes read the copy **without a lock**. Racing a borrow, they could set *Maintenance* (or soft-delete) a copy that had just gone *OnLoan*. The loan then **could never be returned** ("not on loan" / "copy no longer exists") | Those operations now run in a transaction and take `SELECT … FOR UPDATE` on the copy, or on all of a book's copies in id order, **before** reading it. That's the same lock borrowing uses. Lock order stays deadlock-free: inventory locks only copies, and borrowing never waits on copies (`SKIP LOCKED`) | `Concurrent_copy_edit_and_borrow_never_leave_an_inconsistent_loan` (8 parallel rounds; the invariant "active loan ⇔ copy OnLoan" must hold) |
| 2 | Medium | Forwarded headers were trusted from **any** sender while the API port was published on all interfaces, so clients could forge `X-Forwarded-For` and evade the login rate limit | API, database and pgAdmin ports are bound to **127.0.0.1**. Forwarded headers are trusted only from private networks (configurable `ReverseProxy:KnownNetworks`) | Verified with `docker compose ps` (ports `127.0.0.1:…`) |
| 3 | Medium | The `.env.example` placeholder JWT key passed validation (it is ≥ 32 bytes), so a copy-paste deployment would sign tokens with a public key | Startup validation rejects keys containing `change-me`, with instructions to generate a real one | `Placeholder_signing_key_prevents_startup` |
| 4 | Medium-low | Deactivated or demoted users kept their powers until their token expired (≤ 60 min) | `JwtBearerEvents.OnTokenValidated` re-checks the account (exists, active, same role) on every request: one primary-key lookup | `Existing_token_stops_working_when_account_is_deactivated_or_demoted` |
| 5 | Low | `?q=-` normalized to an empty ISBN, whose `%%` pattern matched **every** book | The ISBN clause is skipped when the normalized value is empty; `isbn=-` matches nothing | `Separator_only_search_does_not_return_the_whole_catalog` (3 cases) |
| 6 | Low | File logging silently failed in Docker (non-root user, root-owned `/app`) | The Dockerfile creates `/app/logs` owned by the app user | Verified: `library-api-YYYYMMDD.json` written in the container |
| 7 | Low | The circulation desk showed at most 50 overdue loans | The overdue list is paginated | Type-check + component tests |

**Areas the reviewer confirmed as clean:**
- SQL injection: all raw SQL is parameterized and LIKE input is escaped.
- Double-lending protection.
- Deadlock freedom in borrow and return.
- The authorization matrix and ownership checks.
- No stack traces leaked in production; JWT validation settings.
- No committed secrets.
- Frontend session handling, with no duplicated business logic.
- The Docker start-up path for new developers.

### Deviations from the Phase 1 plan (all deliberate and documented)
| Plan | Final | Why |
|---|---|---|
| Custom `IClock` | .NET 8 `TimeProvider` | Built-in and fakeable (`FakeTimeProvider`) |
| `GENERATED ALWAYS` identity | `BY DEFAULT` (EF default) | Seeds and tests may insert explicit ids |
| Unique `(book_id, author_order)` index | `DEFERRABLE INITIALLY DEFERRED` constraint | Reordering authors in one transaction |
| Plain `ORDER BY title` | `COLLATE "und-x-icu"` | Same correct A–Z order on every database |
| Concurrency via conditional `UPDATE` | `FOR UPDATE [SKIP LOCKED]` row locks + partial unique indexes | Clean semantics for "any copy" vs "this copy" and for limits |
| MSW for frontend tests | `vi.mock` of the endpoint module | Simpler for the scope; same isolation |
| Node 20 | Node 22 LTS | Node 20 is end-of-life |
| Access token valid until expiry | Re-validated per request | Review finding #4 |

## 4. Final verification
| Check | Result |
|---|---|
| Backend build (warnings as errors) | ✅ |
| Backend unit tests | ✅ 96 |
| Backend integration tests (real PostgreSQL) | ✅ 125 |
| Same suites inside Docker (`--profile test`) | ✅ 96 + 125, exit 0 |
| Frontend type-check, lint, unit/component tests | ✅ 28 |
| Playwright E2E inside Docker against the production build (`--profile e2e`) | ✅ 10/10 |
| `docker compose up -d --build` from the repository | ✅ all services healthy; migrator exit 0 |
| Requirement checklist (Phase 1 §2 and §3) | ✅ every FR/TR implemented and tested; see [testing.md](testing.md) |

## 5. Known limitations & recommended next steps
1. **.NET 8 reached end of support on 10 Nov 2026.** It was kept because it was mandated. Upgrading to **.NET 10 LTS** is mostly a target-framework and package-version change, thanks to the layering.
2. **Docker Desktop 4.9 on the development Mac** is too old for Testcontainers 4.x. Updating Docker Desktop enables plain `dotnet test`; `TEST_DB_CONNECTION` and the Compose test profile already work.
3. **ESLint 9** is end-of-life; upgrade to ESLint 10.
4. **Product ideas:** reservations/holds, renewals, fines, email reminders for due dates, refresh tokens, an audit log of inventory changes, keyset pagination for very large catalogs, and an OpenAPI-generated TypeScript client.

## 6. What you learned (whole project)
- Turning requirements into an approved architecture before writing code, then evolving it deliberately.
- Three-tier layering with dependency inversion inside a modular monolith.
- Letting the **database guarantee integrity** (constraints, partial indexes, locks) instead of trusting application code alone.
- Concurrency: race conditions, pessimistic locking, lock ordering, and testing races for real.
- API craftsmanship: validation, ProblemDetails, logging, correlation, health checks, OpenAPI.
- Security in depth: hashing, JWT, RBAC, resource ownership, rate limiting, CSP, secrets, and re-validating identity.
- Frontend state architecture, and why the UI must not own business rules.
- A test pyramid that found real bugs at every layer, and containers that catch environment drift.
- The value of an independent review: **seven real issues**, including a high-severity race, survived every earlier test.

## 7. How this connects
This phase closes the loop on Phase 1. Every requirement in `docs/requirements.md` maps to working, tested, documented functionality, and a new developer can run, test and understand the system from the README alone.
