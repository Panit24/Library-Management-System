# Phase 3: Backend Solution Setup & Infrastructure

**Status:** complete

## 1. Objective
Create the remaining tiers (`Library.Application`, `Library.Api`) and the two test projects. Wire them together with dependency injection, and add the cross-cutting infrastructure every feature will rely on: configuration, structured logging, centralized error handling, correlation IDs, Swagger, CORS and health checks.

## 2. Files
| Path | Tier | Purpose |
|---|---|---|
| `src/Library.Application/DependencyInjection.cs` | Business | `AddApplication()`: validators (FluentValidation) and, later, services |
| `src/Library.Application/Common/Exceptions/*` | Business | `NotFoundException` (404), `ConflictException` (409) |
| `src/Library.Infrastructure/DependencyInjection.cs` | Data access | `AddInfrastructure()`: DbContext, `DatabaseOptions` validated at startup, DB readiness check, `TimeProvider` |
| `src/Library.Api/Program.cs` | Presentation | Composition root and HTTP pipeline |
| `src/Library.Api/Errors/*` | Presentation | `ExceptionProblemMapper` (pure rules) + `GlobalExceptionHandler` (`IExceptionHandler`) |
| `src/Library.Api/Middleware/CorrelationIdMiddleware.cs` | Presentation | `X-Correlation-Id` in/out, pushed into every log event |
| `src/Library.Api/Configuration/*` | Presentation | `AddPresentation()`, CORS options, route prefix, health JSON writer |
| `src/Library.Api/appsettings*.json` | — | Settings. **No secrets.** The dev connection string uses local trust auth |
| `tests/Library.UnitTests` | Tests | 39 tests: domain rules (ISBN, copy and loan state machines, book rules) + exception mapping |
| `tests/Library.IntegrationTests` | Tests | 15 tests: health, ProblemDetails, correlation ID, Swagger and migrations, against real PostgreSQL |
| `Directory.Packages.props`, `tests/Directory.Build.props` | — | Versions pinned to the .NET 8–compatible lines; shared test settings |

## 3. Design decisions

### 3.1 One registration method per tier
`Program.cs` reads like a table of contents: `AddPresentation()`, `AddApplication()`, `AddInfrastructure()`. Each tier hides its internals, and the API is the only project that knows about all three. That makes it the composition root. This is the *Dependency Inversion* principle in practice: Infrastructure references Application (to implement its interfaces) and never the other way round.

### 3.2 Configuration validated at startup (fail fast)
`DatabaseOptions` uses `.Validate(...).ValidateOnStart()`. A missing connection string makes the app refuse to start with a clear message, instead of failing on the first request. `AddInfrastructure()` reads configuration **through DI** rather than taking an `IConfiguration` argument, so test overrides (`UseSetting`) and environment variables are always respected.

### 3.3 Centralized error handling
- Controllers and services just *throw*. The .NET 8 `IExceptionHandler` turns exceptions into **RFC 7807 ProblemDetails**:

| Exception | Status |
|---|---|
| `ValidationException` (FluentValidation) | 400, with `errors` per field |
| `NotFoundException` | 404 |
| `ConflictException`, `DomainException` | 409 |
| anything else | 500. The detail is hidden outside Development, so no stack traces or connection strings leak |

- The mapping is a **pure static function**, so it is unit-tested without a web server (SRP).
- Every problem carries `traceId` and `correlationId`. `UseStatusCodePages()` gives empty 404/405 responses the same shape, so the frontend handles **one** error format.
- Expected failures (4xx) are logged at Information without a stack trace. Real failures (5xx) are logged at Error with the exception. Logging uses source-generated `[LoggerMessage]` methods, which are faster and avoid boxing.

### 3.4 Structured logging with Serilog
| Sink | Format | Why |
|---|---|---|
| Console | Human-readable, includes `CorrelationId` | `dotnet run` and `docker logs` |
| Rolling file `logs/library-api-*.json` | Compact JSON (CLEF) | Machine-parsable; every property (`StatusCode`, `Elapsed`, `CorrelationId`…) is queryable, e.g. with Seq or jq |

`UseSerilogRequestLogging()` writes **one** summary event per request instead of ASP.NET's chatty default. Levels are configured in `appsettings` (EF SQL logging is on in Development only).
*Alternative:* the built-in `ILogger` console logger, which is simpler but less structured and has no file sink.

### 3.5 Correlation IDs
The middleware accepts a client- or proxy-supplied `X-Correlation-Id` **only if it is short and alphanumeric**, which prevents log and header injection. Otherwise it generates one. The ID is echoed in the response, attached to all log events of that request via `LogContext`, and shown in ProblemDetails. When a user reports "error abc123", you can find every related log line.

### 3.6 Health checks: liveness vs readiness
- `/health/live` checks no dependencies: "the process is running". If this fails, the container should be restarted.
- `/health/ready` checks the database (`AddDbContextCheck`): "I can serve traffic". If this fails, the instance stops receiving traffic, but restarting wouldn't help because the database is the problem.

Docker Compose uses readiness in Phase 11. A test proves that when the DB is unreachable, ready returns 503 while live still returns 200.

### 3.7 Other choices
| Choice | Reason |
|---|---|
| `InvariantGlobalization=true` | An API must not format data using the server's locale (this Mac uses the Buddhist calendar). It also makes the Docker image smaller (no ICU) |
| URL versioning `/api/v1` (a constant, not a package) | Visible and simple; a versioning library would be overkill for one version |
| Enums serialized as strings | `"OnLoan"` is self-describing for the React client |
| Swagger behind `Swagger:Enabled` | On in Development and Docker, off by default elsewhere |
| CORS origins from configuration | The React dev server (5173) and the Docker web app (3000) |
| No empty `IRepository`/`IUnitOfWork` yet | YAGNI: abstractions are introduced by the phase that first needs them |
| `TimeProvider` registered with `TryAdd` | Tests can substitute a fake clock |

### 3.8 Testing infrastructure (built now, used by every later phase)
- **`PostgresDatabase`** has two modes:
  - **Testcontainers** (`postgres:17-alpine`) when Docker is available.
  - **`TEST_DB_CONNECTION`**: creates a uniquely named database on an existing server and drops it afterwards. Used when Docker isn't running, and by the Docker Compose test profile.
- **`LibraryApiFactory`** (`WebApplicationFactory<Program>`) boots the *real* `Program.cs` in memory. Settings are overridden with `UseSetting`, just as environment variables would be in production.
- **`ErrorTriggerController`** is a test-only controller added via `AddApplicationPart`. It proves the real pipeline produces correct ProblemDetails.

## 4. Verification
| Check | Result |
|---|---|
| `dotnet build` (warnings as errors) | ✅ |
| `dotnet run` → `/health/live`, `/health/ready` (real DB), 404 ProblemDetails, Swagger JSON, correlation ID in logs | ✅ |
| Unit tests | ✅ 39/39 |
| Integration tests (real PostgreSQL via `TEST_DB_CONNECTION`) | ✅ 15/15, temporary DB dropped |

Commands (from `/backend`):
```bash
dotnet run --project src/Library.Api            # http://localhost:5080/swagger
dotnet test tests/Library.UnitTests
dotnet test tests/Library.IntegrationTests      # Testcontainers (Docker running)
TEST_DB_CONNECTION="Host=localhost;Database=postgres;Username=postgres" dotnet test tests/Library.IntegrationTests
```

## 5. What you learned
- The composition root and per-tier DI extension methods.
- The Options pattern with startup validation.
- `IExceptionHandler` + ProblemDetails (RFC 7807) for consistent API errors.
- Structured logging: why properties beat string concatenation; request logging; log enrichment.
- Correlation IDs and input sanitization for headers and logs.
- Liveness vs readiness probes.
- `WebApplicationFactory` and Testcontainers for honest integration tests.

## 6. How this connects
- **From Phase 2:** `LibraryDbContextOptions.Configure` is reused by DI and by the tests. The migration is applied to every test database.
- **To Phase 4:** authentication slots into the pipeline after CORS. The test factory already injects `Jwt:SigningKey` and a relaxed rate limit.
- **To Phases 5–8:** every service just throws `NotFoundException`, `ConflictException` or `DomainException`, and gets correct HTTP responses for free.
