# API Reference

- **Interactive documentation (Swagger UI):** `http://localhost:8081/swagger` in Docker (`http://localhost:5080/swagger` with `dotnet run`). Click **Authorize** and paste an `accessToken` from `/auth/login`.
- **Base URL:** `/api/v1`. All bodies are JSON (camelCase); enums are strings (`"OnLoan"`); dates are ISO-8601 UTC.
- **Authentication:** `Authorization: Bearer <JWT>` on every endpoint except register, login and health. Tokens last 60 minutes.

## Roles and policies
| Policy | Roles | Used for |
|---|---|---|
| *(fallback)* | any signed-in user | catalog reads, own loans, dashboard |
| `RequireMember` | Member | self-service borrowing |
| `RequireStaff` | Admin, Librarian | inventory changes, desk lending, full history, user lookup |
| `RequireAdmin` | Admin | creating and changing user accounts |

## Errors (RFC 7807 ProblemDetails)
```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict.",
  "status": 409,
  "detail": "No copies of this book are currently available.",
  "instance": "POST /api/v1/loans/borrow",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00",
  "correlationId": "3f2a9c1e5b7d4e0a9c8b7a6d5e4f3a2b"
}
```
| Status | Meaning |
|---|---|
| 400 | Validation failed. `errors` maps each field to its messages, e.g. `{"Isbn": ["ISBN must be a valid ISBN-10 or ISBN-13…"]}` |
| 401 | Missing, invalid or expired token; wrong credentials |
| 403 | Signed in, but the role isn't allowed |
| 404 | Not found, or someone else's loan (privacy) |
| 409 | Business rule or state conflict: unavailable copy, duplicate ISBN, limit reached, still in use… |
| 429 | Too many login/registration attempts |
| 500 | Unexpected; details hidden outside Development (quote the `correlationId`) |

Every response carries an `X-Correlation-Id` header, which is also present in the server logs.

## Endpoints

### Auth
| Method | Path | Access | Body → Response |
|---|---|---|---|
| POST | `/auth/register` | anonymous | `{email, password, firstName, lastName}` → **201** `AuthResponse` (role Member) |
| POST | `/auth/login` | anonymous | `{email, password}` → **200** `{accessToken, expiresAt, user}` |
| GET | `/auth/me` | any | → `UserDto` |

### Users
| Method | Path | Access | Notes |
|---|---|---|---|
| GET | `/users?search=&role=&isActive=&page=&pageSize=` | staff | paged `UserDto` |
| GET | `/users/{id}` | staff | |
| POST | `/users` | admin | `{email, password, firstName, lastName, role}` → 201 |
| PATCH | `/users/{id}` | admin | `{role?, isActive?}`; you can't demote or deactivate yourself (409) |

### Books & copies
| Method | Path | Access | Notes |
|---|---|---|---|
| GET | `/books` | any | **search**, see below → paged `BookSummaryDto` |
| GET | `/books/{id}` | any | `BookDetailsDto`: authors (primary first), categories, copies with shelf, `availableCopies`, `availability` |
| POST | `/books` | staff | `{isbn, title, publisherId, publicationYear, description?, authorIds[], categoryIds[], copies?: [{barcode, shelfId}]}` → 201 |
| PUT | `/books/{id}` | staff | same body without `copies` |
| DELETE | `/books/{id}` | staff | soft delete → 204; 409 while a copy is on loan |
| POST | `/books/{id}/copies` | staff | `{barcode, shelfId, acquiredOn?}` → 201 |
| PUT | `/copies/{id}` | staff | `{shelfId, status}` with status `Available` / `Maintenance` / `Lost` |
| DELETE | `/copies/{id}` | staff | soft-withdraw; 409 while on loan |

#### Search parameters (`GET /books`)
| Parameter | Logic |
|---|---|
| `q` | title **or** author **or** ISBN contains |
| `title`, `author`, `isbn` | field contains (ISBN ignores hyphens) |
| `categoriesAny` (repeatable) | **OR** |
| `categoriesAll` (repeatable) | **AND** |
| `categoriesExclude` (repeatable) | **NOT** |
| `statuses` (repeatable: `Available`, `OnLoan`, `Maintenance`, `Lost`) | **OR**: at least one copy has the status |
| `sort` | `title_asc` (default) · `title_desc` · `author_last_asc` · `author_last_desc` · `author_full_asc` · `author_full_desc` |
| `page`, `pageSize` | 1-based; `pageSize` 1–100 (default 20) |

Example: *Science Fiction AND Fantasy, not Children, available or on loan, by author last name*
```
GET /api/v1/books?categoriesAll=2&categoriesAll=3&categoriesExclude=8&statuses=Available&statuses=OnLoan&sort=author_last_asc
```
```json
{
  "items": [{
    "id": 23, "isbn": "9780345335463", "title": "Dragonflight", "authors": ["Anne McCaffrey"],
    "publisher": "Del Rey", "publicationYear": 1968,
    "categories": [{"id": 3, "name": "Fantasy", "slug": "fantasy"}, {"id": 2, "name": "Science Fiction", "slug": "science-fiction"}],
    "totalCopies": 1, "availableCopies": 1, "availability": "Available"
  }],
  "page": 1, "pageSize": 20, "totalCount": 1, "totalPages": 1, "hasNextPage": false, "hasPreviousPage": false
}
```

### Reference data
`/authors`, `/publishers`, `/categories`, `/shelves` support `GET` (list), `GET /{id}`, `POST`, `PUT /{id}` and `DELETE /{id}`. Reads are open to any user; writes need staff. Deleting an item that is still in use returns 409. A category `slug` is generated from its name if omitted.

### Loans (borrowing, returning, history)
| Method | Path | Access | Notes |
|---|---|---|---|
| POST | `/loans/borrow` | member | `{bookId}`: the system picks an available copy → 201 `LoanDto`; 409 when unavailable, already holding the title, or at the limit |
| POST | `/loans` | staff | `{userId, copyId}` **or** `{userId, barcode}`: desk lending → 201 |
| POST | `/loans/{id}/return` | owner or staff | → 200; 409 if already returned |
| GET | `/loans/{id}` | owner or staff | |
| GET | `/loans/me` | any | the caller's history (filters below; `userId` is ignored) |
| GET | `/loans` | staff | complete history |

History filters: `userId`, `bookId`, `status` (`Active` · `Overdue` · `Returned`), `from`, `to` (borrow date, ISO-8601), `q` (title, ISBN, barcode, borrower name or email), `sort` (`newest` · `oldest` · `due_asc`), `page`, `pageSize`.

`LoanDto`: `id, bookId, bookTitle, bookIsbn, copyId, copyBarcode, borrowerId, borrowerName, borrowerEmail, issuedById, issuedByName, returnedToId, returnedToName, borrowedAt, dueAt, returnedAt, status`.

### Dashboard & health
| Method | Path | Access | Notes |
|---|---|---|---|
| GET | `/dashboard/summary` | any | `{role, member: {...} \| null, staff: {...} \| null}` |
| GET | `/health/live` | anonymous | the process is up |
| GET | `/health/ready` | anonymous | the database is reachable (503 otherwise) |

## Quick try with curl
```bash
TOKEN=$(curl -s -X POST http://localhost:3000/api/v1/auth/login -H 'Content-Type: application/json' \
  -d '{"email":"alice@library.local","password":"Member123!"}' | jq -r .accessToken)
curl -s -H "Authorization: Bearer $TOKEN" "http://localhost:3000/api/v1/books?q=dune" | jq
curl -s -X POST -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"bookId": 2}' http://localhost:3000/api/v1/loans/borrow | jq
```
