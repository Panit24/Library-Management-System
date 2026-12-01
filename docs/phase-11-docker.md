# Phase 11: Docker & End-to-End Testing

**Status:** complete

## 1. Objective
A new developer on **macOS or Windows** clones the repository, creates `.env`, and with **one command** gets the whole system running: React app, API, PostgreSQL and pgAdmin, with migrations and demo data applied automatically. With one more command each, they can run the backend tests and real-browser end-to-end tests. No local .NET or Node installation is needed.

## 2. Architecture
```mermaid
flowchart LR
  Browser -- ":3000" --> web["web<br/>nginx 1.28: static SPA<br/>+ reverse proxy /api"]
  web -- "/api/* (X-Forwarded-For)" --> api["api<br/>ASP.NET Core 8 (non-root)<br/>healthcheck /health/ready"]
  Dev["Developer"] -- ":8081 Swagger" --> api
  api --> db[("db<br/>postgres:17.7<br/>volume pgdata")]
  migrator["migrator (one-shot)<br/>same image, --migrate<br/>EF migrations + seed.sql"] --> db
  pgadmin["pgadmin 9.10<br/>:5050, server pre-registered"] --> db
  subgraph "profile: test"
    tests["tests<br/>SDK image: dotnet test"] --> testdb[("test-db<br/>tmpfs")]
  end
  subgraph "profile: e2e"
    e2e["e2e<br/>Playwright 1.65.1"] --> web
  end
```
**Start-up order is enforced with health checks:** `db` healthy → `migrator` *completed successfully* → `api` healthy → `web`. The API never starts against an un-migrated database, and nginx never proxies to an API that isn't ready.

## 3. Files
| File | Purpose |
|---|---|
| `docker-compose.yml` | All services, health checks, dependencies, volumes, profiles `test` and `e2e` |
| `.env.example` | Every setting with safe placeholders. Copy it to `.env`, which is git-ignored |
| `backend/Dockerfile` | Multi-stage: `build` (SDK) → `test` (runs xUnit) → `runtime` (aspnet + curl, non-root user) |
| `frontend/Dockerfile` | `node:22.23.5-alpine` build → `nginx:1.28-alpine` serving `dist/` |
| `frontend/nginx.conf` | SPA fallback, `/api` proxy, gzip, immutable asset caching, **security headers (CSP, X-Frame-Options, nosniff)** |
| `frontend/Dockerfile.e2e` | Playwright image (browsers matching `@playwright/test` 1.65.1) |
| `frontend/playwright.config.ts`, `frontend/e2e/*.spec.ts` | 10 E2E journeys (desktop + mobile) |
| `docker/pgadmin/servers.json` | Pre-registers the database server in pgAdmin |
| `.dockerignore`, `frontend/.dockerignore` | Keep build contexts small and free of host artefacts (bin/obj, node_modules) |
| `Library.Infrastructure/Persistence/DatabaseInitializer.cs` | `--migrate` mode: apply migrations, then the idempotent seed |

## 4. Design decisions
| Decision | Why | Alternative |
|---|---|---|
| **Separate one-shot migrator** (same image, `--migrate`) | Migrations are a deployment step. With several API replicas, migrate-on-startup would race. A failed migration stops the deployment *before* the API serves traffic | Migrate in `Program.cs` at startup (simpler, unsafe with replicas); an EF migration bundle (extra build artefact, per-architecture) |
| **Same API image for migrator and api** | One build, one artefact; the migrator can't drift from the API's model | A separate migrator image |
| **nginx reverse proxy, same origin** | The browser only talks to `:3000`, so no CORS, and the API host isn't baked into the JS bundle | Serving the SPA from Kestrel; calling the API cross-origin |
| **Forwarded headers trusted (`ReverseProxy:TrustForwardedHeaders`)** | Without it every request appears to come from nginx, and the per-IP login limit would throttle all users together. Trade-off: it's only safe where clients can't reach the API directly with forged headers. In production you would not publish the API port, or you'd restrict known proxies | Rate-limit at nginx instead |
| **Multi-stage builds** | Runtime images contain no SDK or source; smaller and less attack surface | Single-stage SDK image (≈4× larger) |
| **Restore layer before copying sources** | Editing C#/TS reuses the cached `dotnet restore` / `npm ci` layer; rebuilds take seconds | Copy everything first (re-downloads packages on every change) |
| **Non-root runtime user** (`$APP_UID`) | Least privilege if the process is compromised | Root (the default in many images) |
| **Health checks:** `pg_isready`, `/health/ready`, `/healthz` | `depends_on: condition` waits for real readiness, not just "container started" | `sleep` / retry loops |
| **Named volumes** `pgdata`, `pgadmin-data` | Data survives `docker compose down`; `down -v` wipes it on purpose | Bind mounts (permission and line-ending issues on Windows) |
| **Host DB port 5433** | Doesn't clash with a locally installed PostgreSQL on 5432 (as on this Mac) | |
| **Exact image tags** (`postgres:17.7-alpine`, `aspnet:8.0.34`, …) | Reproducible builds; nothing changes underneath you | `latest` |
| **Secrets only via `.env`**, with `${VAR:?message}` | Compose refuses to start with a clear message if a secret is missing; nothing secret is committed | Hard-coded defaults |
| **Test profile uses `TEST_DB_CONNECTION`** against a tmpfs PostgreSQL | No Docker-in-Docker socket mounting (awkward on Windows) | Testcontainers inside a container |

### Cross-platform notes (macOS Intel/Apple Silicon, Windows)
- Every image is multi-architecture (amd64 + arm64).
- `.gitattributes` forces **LF** line endings, so shell snippets in containers work when cloned on Windows.
- No host scripts are required. Commands work the same in zsh, bash and PowerShell (only `cp` vs `Copy-Item` differs; both are shown in the README).
- Windows: Docker Desktop with the WSL 2 backend is recommended.

## 5. Problems met and fixed
| Problem | Cause | Fix / lesson |
|---|---|---|
| The API image build failed with CA1861 errors in migrations | The root `.editorconfig` (marks migrations as generated) wasn't in the Docker build | `COPY .editorconfig`. *A container build is a clean machine: it exposes hidden local dependencies* |
| The migrator crashed: "Connection already open" | EF left its connection open after `MigrateAsync` | The seed uses its own `NpgsqlConnection` |
| Port 8080 was busy on this Mac (Apache httpd) | Local environment | `API_PORT=8081` in `.env`; documented |
| `dotnet test` (Testcontainers) failed: *client version 1.44 is too new, max 1.41* | Docker Desktop 4.9 (2022) is older than Testcontainers 4.x supports | A clear error message pointing to `TEST_DB_CONNECTION` or the Compose test profile; recommendation to update Docker Desktop. A null-safe fixture cleanup stops the real error being hidden |
| E2E: the search box had no accessible name | MUI puts `aria-label` on the wrapper `<div>`, not the `<input>` | `DebouncedTextField` routes it to the input. **An accessibility bug found by E2E tests** |
| E2E: pressing Escape in an autocomplete closed the whole *Add book* dialog | Standard MUI dialog behaviour | Test helper selects by typing; no Escape needed |
| E2E: a flaky multi-select | A URL update re-rendered the field while the test typed | The helper waits for the chip before the next action; verified 3 runs in a row |

## 6. E2E suite (Playwright)
| Spec | Journey |
|---|---|
| `auth.spec.ts` | Register → member-only navigation + 403 on staff page; generic login error; deep link survives sign-in; sign-out resets for the next user |
| `catalog.spec.ts` | *Sci-Fi AND Fantasy* → Dragonflight, state kept in the URL across reload; *Fantasy NOT Children*; free-text search; author sort; pagination |
| `circulation.spec.ts` | Member borrows, gets the duplicate-borrow refusal, returns, sees history. Librarian catalogues a new book with a copy, lends it by barcode, gets the refusal on re-lending, processes the return, finds it in history. Admin creates a librarian who can use the desk |
| `responsive.spec.ts` (Pixel 7) | Hamburger navigation and the filters drawer on a phone screen |

Each run registers fresh users and creates uniquely named books, so the suite is **repeatable against the same database** and relies on seed data only for read-only checks.

## 7. Verification
| Check | Result |
|---|---|
| `docker compose up -d --build` from clean | ✅ db healthy → migrator exit 0 (2 migrations + seed) → api healthy → web |
| Web `:3000`, SPA deep link, `/api` via nginx, Swagger `:8081`, pgAdmin `:5050`, security headers, login through nginx | ✅ |
| `docker compose --profile test run --rm tests` | ✅ 96 unit + 119 integration, exit 0 |
| `docker compose --profile e2e run --rm e2e` | ✅ 10/10 against the production build |
| E2E locally against dev servers | ✅ 10/10, three runs in a row |
| `down` + `up`: data persisted (7 loans before and after); migrator re-run is a no-op | ✅ |

## 8. What you learned
- Multi-stage Docker builds, layer caching, non-root images.
- Compose orchestration with health-check-based start-up ordering and one-shot jobs.
- Reverse proxies: same-origin SPA hosting, forwarded headers and their security trade-off, security headers and CSP.
- Configuration and secrets via environment variables (`__` nesting, `${VAR:?}` guards).
- Writing deterministic, repeatable E2E tests; how E2E tests surface accessibility bugs.
- Environment drift: why "it builds on my machine" isn't enough, and how containers catch it.

## 9. How this connects
- **Phase 3:** health checks and configuration-through-environment were designed for exactly this.
- **Phase 4:** the JWT signing key now comes from `.env`, never from source.
- **Phase 10:** the same suites run inside containers.
- **To Phase 12:** the README documents these exact commands for a new developer.
