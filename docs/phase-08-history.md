# Phase 8: Transaction History

**Status:** complete

## 1. Objective
Keep and expose a **complete history** of every borrowing and return transaction, with user information, book information, borrow date, return date and status. Also provide **personal history** for members and a **role-aware dashboard**.

## 2. Endpoints
| Method & path | Access | Purpose |
|---|---|---|
| GET `/api/v1/loans` | Staff | Complete history, filterable, sortable, paged |
| GET `/api/v1/loans/me` | Any user | The caller's own history (same filters) |
| GET `/api/v1/loans/{id}` | Owner or staff | One transaction (Phase 7) |
| GET `/api/v1/dashboard/summary` | Any user | Members: their loans and counters. Staff: inventory and circulation statistics |

**Filters:**
- `userId`, `bookId`
- `status` = `Active` | `Overdue` | `Returned`
- `from` / `to` (borrow date, ISO 8601)
- `q`: title, ISBN, copy barcode, borrower name or email
- `sort` = `newest` (default) | `oldest` | `due_asc`
- `page`, `pageSize`

**Each entry (`LoanDto`):**
- **User:** borrower id, name, email; who issued it; who received the return.
- **Book:** id, title, ISBN; copy id and barcode.
- **Dates:** borrowed, due, returned.
- **Status:** `Active`, `Overdue` or `Returned`.

## 3. Files
- `Application/Circulation/HistoryService.cs`: history and dashboard use cases.
- `Application/Circulation/DashboardDtos.cs`: dashboard DTOs + the `IDashboardQueries` port.
- `Infrastructure/Persistence/Repositories/LoanRepository.cs`: `SearchAsync`, shared `History()` / `ToDto()`.
- `Infrastructure/Persistence/Repositories/DashboardQueries.cs`: aggregate counts.
- `Api/Controllers/LoansController.cs` (history endpoints), `DashboardController.cs`.

## 4. Design decisions

### 4.1 The `loans` table *is* the transaction log
Each row records the **borrow** event (`borrowed_at`, `issued_by_id`) and, later, the **return** event (`returned_at`, `returned_to_id`), as approved in A7. Loans are never deleted (FK `RESTRICT`, no delete endpoint), so the history is complete by construction.
- *Alternative:* an append-only `loan_events` table (BORROWED, RETURNED, …), i.e. event sourcing light. It gives a richer audit trail (renewals, fines), but every "current state" query needs aggregation. It's worth considering if the business grows renewals and holds.

### 4.2 History survives catalog changes
History queries use `IgnoreQueryFilters()`, so loans of **soft-deleted** books and copies still show their title and barcode. A test deletes a book after its loan and checks that the history entry is intact.

### 4.3 "Overdue" is computed at read time
The status shown is `Returned` if returned, else `Overdue` if `due_at < now`, else `Active`. The current time comes from `TimeProvider` and is passed into the SQL as a parameter. Nothing needs a nightly job, and nothing can be stale. The status filter is translated into SQL predicates, so it stays index-friendly (`ix_loans_status_due_at`).

### 4.4 Never trust a client-supplied identity
`/loans/me` **overwrites** any `userId` in the query string with the caller's id (`criteria with { UserId = me }`). There's a test that passes another user's id and still gets only the caller's own loans. Authorization is decided on the server from the token, never from parameters.

### 4.5 Dashboard as a read-only *query service*
`IDashboardQueries` returns DTOs built from `COUNT` queries. It is neither a repository (no entities, no writes) nor part of the unit of work. This is a light CQRS-style split: **commands** go through domain entities and repositories, while **read models** are projected straight from the database.

| Member dashboard | Staff dashboard |
|---|---|
| Active, overdue and due-in-3-days counts; returned total; the limit; current loans, most urgent first | Titles; copies (available / on loan / unavailable); active and overdue loans; active members; loans in the last 30 days; the 10 most recent transactions; the 10 most overdue loans |

There's an invariant test: `available + onLoan + unavailable == totalCopies`.

## 5. Verification
| Check | Result |
|---|---|
| Unit tests (+ forced own-id, role-aware dashboard) | ✅ 70 |
| Integration tests (+10: complete entry fields; personal isolation; member 403 on full history; Active/Overdue/Returned filters; book/barcode/date filters + oldest sort; paging newest-first; history after book deletion; invalid filters → 400; member and staff dashboards) | ✅ 103 |

## 6. What you learned
- Designing an audit trail: what to record, and why rows are never deleted.
- Deriving time-dependent status at query time.
- Server-side authorization over client parameters.
- Query services vs repositories (a first step toward CQRS).

## 7. How this connects
- **From Phase 7:** every borrow and return writes the row this phase reads.
- **From Phase 5:** soft delete keeps the history readable after catalog changes.
- **To Phase 9:** the React app's dashboard, *My Loans* and *Transaction History* pages consume these endpoints directly.
