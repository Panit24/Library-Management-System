# Phase 4: Authentication & Authorization

**Status:** complete

## 1. Objective
Secure the API:
- **JWT** authentication and **BCrypt** password storage.
- **Role-based access control** for Admin, Librarian and Member.
- Registration, login and user administration endpoints.

## 2. Files
| Path | Tier | Purpose |
|---|---|---|
| `Application/Identity/*` | Business | `AuthService`, `UserService`, request/response DTOs, validators, ports (`IPasswordHasher`, `ITokenService`, `IUserRepository`) |
| `Application/Common/Interfaces/ICurrentUser.cs`, `IUnitOfWork.cs` | Business | Caller identity abstraction; transaction boundary |
| `Application/Common/Models/PagedResult.cs`, `Common/Validation/ValidationExtensions.cs` | Business | Paging contract; reusable rules (password, email, paging) |
| `Infrastructure/Identity/*` | Data access | `BcryptPasswordHasher`, `JwtTokenService`, `JwtOptions`, `PasswordHashingOptions` |
| `Infrastructure/Persistence/UnitOfWork.cs`, `ConstraintViolationTranslator.cs` | Data access | Save/transaction; PostgreSQL 23505/23503/23514 → `ConflictException` |
| `Infrastructure/Persistence/Repositories/UserRepository.cs` | Data access | User persistence and DTO projections |
| `Api/Auth/Policies.cs`, `HttpCurrentUser.cs` | Presentation | Policies + fallback policy; claims → `ICurrentUser` |
| `Api/Configuration/SecurityExtensions.cs` | Presentation | JwtBearer validation, authorization, rate limiting |
| `Api/Controllers/AuthController.cs`, `UsersController.cs` | Presentation | `/api/v1/auth/*`, `/api/v1/users/*` |
| `Domain/Identity/Role.cs` | Domain | `RoleNames.ToId/FromId/IsStaff` |

## 3. Endpoints
| Method & path | Access | Result |
|---|---|---|
| POST `/api/v1/auth/register` | Anonymous, rate-limited | 201 + token (always role **Member**) · 400 · 409 |
| POST `/api/v1/auth/login` | Anonymous, rate-limited | 200 + token · 401 (generic message) |
| GET `/api/v1/auth/me` | Any authenticated user | 200 · 401 |
| GET `/api/v1/users?search=&role=&isActive=&page=&pageSize=` | Staff | 200 paged · 403 |
| GET `/api/v1/users/{id}` | Staff | 200 · 404 |
| POST `/api/v1/users` | Admin | 201 (any role, e.g. Librarian) |
| PATCH `/api/v1/users/{id}` `{role?, isActive?}` | Admin | 200 · 409 when demoting or deactivating yourself |

## 4. Design decisions

### 4.1 Authentication flow
```mermaid
sequenceDiagram
  participant C as Client (React)
  participant A as AuthController
  participant S as AuthService
  participant R as UserRepository
  participant H as BcryptPasswordHasher
  participant T as JwtTokenService
  C->>A: POST /auth/login {email, password}
  A->>S: LoginAsync
  S->>R: GetByEmailAsync (citext = case-insensitive)
  S->>H: Verify(password, hash or dummy hash)
  alt valid & active
    S->>T: CreateAccessToken(user)
    T-->>C: 200 {accessToken, expiresAt, user}
  else
    S-->>C: 401 "Invalid email or password."
  end
  C->>A: GET /auth/me (Authorization: Bearer …)
  Note over A: JwtBearer validates signature, issuer, audience, lifetime
```

### 4.2 Passwords: BCrypt
- BCrypt is **slow on purpose** (work factor 12 ≈ 250 ms). That makes brute force expensive. It is **salted** per password, so identical passwords produce different hashes and rainbow tables are useless.
- Passwords must be 8–72 bytes and contain a letter and a digit. 72 bytes is BCrypt's input limit; anything longer would be *silently truncated*, so it is rejected instead.
- The work factor is configurable (`PasswordHashing:WorkFactor`, validated 4–16). Tests use 4 for speed.
- *Alternatives:* Argon2id is the current OWASP first choice; PBKDF2 is what ASP.NET Identity uses. BCrypt was **mandated** and remains a sound choice.

### 4.3 Preventing account enumeration
- Wrong password and unknown email return the **same** 401 message.
- For an unknown email, the service still runs `Verify()` against a dummy hash, so the **response time** doesn't reveal whether the account exists.
- Deactivated accounts get the same generic 401.

### 4.4 JWT access tokens
| Claim | Value |
|---|---|
| `sub` | user id |
| `email`, `name` | profile |
| `role` | Admin / Librarian / Member |
| `jti` | unique token id |
| `iss`, `aud`, `exp`, `nbf`, `iat` | validated by the API |

- The token is HS256-signed with a key of **at least 32 bytes**, checked at startup.
- `MapInboundClaims = false` keeps claim names as issued (no legacy SOAP-style claim URIs).
- `ValidAlgorithms = [HS256]` blocks algorithm-confusion attacks.
- ClockSkew is 1 minute.
- **Secrets:** the signing key is never committed.
  - In **Development**, if none is configured, a random key is generated per process. That's zero setup; the cost is that tokens become invalid after a restart.
  - Otherwise it must come from `dotnet user-secrets` or an environment variable (`Jwt__SigningKey`). Docker uses `.env` in Phase 11.
- *Trade-off (A10):* there is no refresh token. When the 60-minute token expires, the user logs in again. Revocation isn't immediate either: a deactivated user's existing token stays valid until it expires. Mitigations would be short lifetimes, a `security_stamp` check, or refresh tokens with a revocation list.

### 4.5 Authorization: policies over roles, secure by default
- `RequireStaff` (Admin or Librarian), `RequireAdmin` and `RequireMember`. Controllers reference *capabilities*, so remapping roles is a one-line change.
- The **fallback policy** requires authentication for **every** endpoint unless it is marked `[AllowAnonymous]`, so forgetting an attribute fails *closed*. A side effect, covered by a test: anonymous requests to unknown URLs get 401 rather than 404, so attackers can't probe which routes exist.
- Resource-level rules ("a member may return only *their own* loan") live in the business layer through `ICurrentUser`, which keeps them testable without HTTP (used in Phase 7).
- 401 means "who are you?" (no or invalid token). 403 means "I know you, but no". Both return ProblemDetails, because `UseStatusCodePages` wraps the authentication middleware.

### 4.6 Rate limiting
ASP.NET Core's built-in rate limiter allows a fixed window of 10 requests per minute per IP on `/auth/register` and `/auth/login`, and returns **429** when exceeded. It is configurable through `RateLimiting:AuthPermitLimit`.

### 4.7 Unit of Work + database errors → 409
`IUnitOfWork.SaveChangesAsync` translates PostgreSQL errors by **constraint name** into friendly `ConflictException`s. For example, two concurrent registrations with the same email both pass the "email exists?" check, but the loser hits `ix_users_email` and gets a clean **409** instead of a 500. This is the pattern Phase 7 relies on for concurrent borrowing.

### 4.8 Repository pattern, used where it pays off
`IUserRepository` exposes **intent-revealing** methods (`EmailExistsAsync`, `SearchAsync`), not a generic CRUD surface. It returns entities for commands and **DTO projections** for queries, so password hashes never leave the data layer. Services depend on these interfaces, so `AuthService` is unit-tested with NSubstitute fakes and no database.

### 4.9 Admin guard rail
An admin cannot deactivate or demote **themselves** (409). This stops the last admin from locking everyone out by accident.

## 5. Verification
| Check | Result |
|---|---|
| Unit tests | ✅ 47 (incl. AuthService: hashing, duplicate email, weak passwords, timing equalizer, inactive user) |
| Integration tests | ✅ 36 (register, case-insensitive duplicate email, role injection ignored, validation errors, login, identical 401s, deactivated user, missing/malformed/forged tokens, RBAC matrix 401/403/200, admin creates librarian, deactivate, self-demotion guard, paging validation) |
| Manual: seeded admin, librarian and member log in against the running API; member gets 403 on `/users` | ✅ |

## 6. What you learned
- Authentication vs authorization; 401 vs 403.
- How JWT works: claims, signature, validation parameters, and why the algorithm is pinned.
- Password storage: hashing ≠ encryption, salts, work factors, BCrypt's 72-byte limit.
- Defending against account enumeration and brute force (generic errors, timing equalization, rate limiting).
- Policy-based authorization and a secure-by-default fallback policy.
- Secrets management: user-secrets, environment variables, an ephemeral development key.
- Mocking dependencies in unit tests with NSubstitute.

## 7. How this connects
- **From Phase 3:** auth failures flow through the same ProblemDetails pipeline, and the test fixture now creates users of any role and logs them in.
- **To Phase 5:** inventory endpoints are `[Authorize(Policy = RequireStaff)]`; catalog reads need any authenticated user (A17).
- **To Phase 7:** `ICurrentUser` drives self-borrow and own-loan-only returns. `IUnitOfWork.ExecuteInTransactionAsync` plus the constraint translator give race-safe 409s.
