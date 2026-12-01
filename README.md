# Library Management System

A learning project that builds an enterprise-style library system with **ASP.NET Core 8 Web API**, **React + TypeScript** and **PostgreSQL**. It uses a three-tier modular monolith and is tested with xUnit and Testcontainers, with a Docker Compose setup for running and testing everything.

> 🚧 **Work in progress.** The project is built in 12 reviewed phases. The full README, with all 17 required sections, is completed in Phase 12.

## Progress

| Phase | Topic | Status | Notes |
|---|---|---|---|
| 1 | Requirements analysis & architecture | ✅ | [docs/phase-01-architecture.md](docs/phase-01-architecture.md) |
| 2 | Database schema & ERD | ✅ | [docs/phase-02-database.md](docs/phase-02-database.md), [docs/erd.md](docs/erd.md) |
| 3 | Backend solution setup & infrastructure | ✅ | [docs/phase-03-backend-infrastructure.md](docs/phase-03-backend-infrastructure.md) |
| 4 | Authentication & authorization | ✅ | [docs/phase-04-authentication.md](docs/phase-04-authentication.md) |
| 5 | Book inventory management | ✅ | [docs/phase-05-inventory.md](docs/phase-05-inventory.md) |
| 6 | Search, filtering, pagination, sorting | ✅ | [docs/phase-06-search.md](docs/phase-06-search.md) |
| 7 | Borrowing & returning | ✅ | [docs/phase-07-borrowing.md](docs/phase-07-borrowing.md) |
| 8 | Transaction history | ✅ | [docs/phase-08-history.md](docs/phase-08-history.md) |
| 9 | React frontend | ✅ | [docs/phase-09-frontend.md](docs/phase-09-frontend.md) |
| 10 | Unit & integration tests | ✅ | [docs/phase-10-testing.md](docs/phase-10-testing.md), [docs/testing.md](docs/testing.md) |
| 11 | Docker & end-to-end testing | ✅ | [docs/phase-11-docker.md](docs/phase-11-docker.md) |
| 12 | Final documentation & code review | ⏳ | |

## Repository layout (so far)

```
backend/
  src/Library.Domain/           Business layer (core): entities and domain rules
  src/Library.Infrastructure/   Data access layer: EF Core 8 + Npgsql, migrations
database/
  schema.sql                    PostgreSQL creation script (generated from migrations)
  seed.sql                      Idempotent demo data
  tests/verify-constraints.sql  Database integrity self-tests
frontend/                       React 19 + TypeScript SPA (Vite, MUI, TanStack Query, React Router)
docs/                           Requirements, architecture, ERD, per-phase learning logs
```

## Quick start: local database (Phase 2)

Prerequisites: the **.NET 8 SDK**, and PostgreSQL running on `localhost:5432` with user `postgres`.

```bash
createdb -h localhost -U postgres library-management-system

cd backend
dotnet tool restore
dotnet ef database update --project src/Library.Infrastructure --startup-project src/Library.Infrastructure

cd ..
psql -h localhost -U postgres -d library-management-system -f database/seed.sql
psql -h localhost -U postgres -d library-management-system -f database/tests/verify-constraints.sql
```

If your database uses a different connection, set `LIBRARY_DB_CONNECTION`, for example:
`export LIBRARY_DB_CONNECTION="Host=localhost;Database=library-management-system;Username=postgres;Password=..."`

### Demo accounts (development only)

| Email | Password | Role |
|---|---|---|
| admin@library.local | Admin123! | Admin |
| librarian@library.local | Librarian123! | Librarian |
| alice@library.local | Member123! | Member |
| bob@library.local | Member123! | Member |
