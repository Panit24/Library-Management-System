# Phase 7: Borrowing & Returning

**Status:** complete

## 1. Objective
- Members borrow books themselves.
- Librarians assign specific copies to users at the desk.
- Both can process returns.

Availability, dates and the current borrower must always be correct, **including when many people act at the same instant**.

## 2. Endpoints
| Method & path | Access | Behaviour |
|---|---|---|
| POST `/api/v1/loans/borrow` `{bookId}` | Member | Claims *any* available copy of the title → 201. 404 for an unknown title; 409 when none is available, the user already holds the title, or the limit is reached |
| POST `/api/v1/loans` `{userId, copyId \| barcode}` | Staff | Lends a *specific* copy (e.g. a scanned barcode) → 201. 409 if the copy isn't available or the user is inactive or at the limit |
| POST `/api/v1/loans/{id}/return` | Owner or staff | Closes the loan, records `returned_at` and who received it, and makes the copy Available. 409 if already returned. 404 for someone else's loan (member) |
| GET `/api/v1/loans/{id}` | Owner or staff | Loan with book, copy, borrower, issuer, receiver, dates, status |

## 3. Business rules
| # | Rule | Where it is enforced |
|---|---|---|
| BR-1 | Only an `Available`, non-deleted copy can be lent | SQL `WHERE status='Available'` + row lock; domain `Loan.Open` → `BookCopy.MarkOnLoan` |
| BR-2 | At most one open loan per copy | Row lock **+** partial unique index `ux_loans_active_copy` |
| BR-3 | No duplicate active borrowing of the same title by one user | Service check under the user lock **+** `ux_loans_active_borrower_book` |
| BR-4 | Max active loans per user (`LoanPolicy:MaxActiveLoansPerUser`, default 5) | Service, under the user lock |
| BR-5 | Due date = borrow date + `LoanPolicy:LoanPeriodDays` (14) | `Loan.Open` |
| BR-6 | Deactivated users can't borrow or be assigned | Service |
| BR-9 | Return only once | `SELECT … FOR UPDATE` on the loan + domain check → 409 |
| BR-10 | A return records the date and the receiver, and frees the copy, atomically | One transaction |
| BR-11 | Members return only their own loans; staff any | Service via `ICurrentUser` |
| BR-12 | Overdue = Active and `due_at < now` (derived, never stored) | Read model |

## 4. Design decisions

### 4.1 One transaction per operation, with pessimistic row locks
```mermaid
sequenceDiagram
  participant A as Member A
  participant B as Member B
  participant DB as PostgreSQL
  A->>DB: BEGIN; lock user A (FOR UPDATE)
  B->>DB: BEGIN; lock user B (FOR UPDATE)
  A->>DB: SELECT copy … status='Available' LIMIT 1 FOR UPDATE SKIP LOCKED  → copy #7 (locked)
  B->>DB: same query → copy #7 is locked, SKIPPED → no row
  B-->>B: 409 "No copies available"
  A->>DB: UPDATE copy #7 SET status='OnLoan'; INSERT loan; COMMIT
```
- **`FOR UPDATE SKIP LOCKED`** for self-borrow: concurrent members each claim a *different* copy, or get an instant 409 when there is none. Nobody waits in a queue for a copy someone else is taking. This is the same technique job queues use.
- **`FOR UPDATE`** (waiting) for the desk: the librarian means *this* copy, so the second request waits, then sees `OnLoan` and gets 409.
- **The user row is locked first** in every borrow and assign. One user's requests are therefore serialized, which makes "count active loans < limit" and "doesn't already hold this title" race-free. Without it, a double-click could borrow the same title twice.
- **Fixed lock order** (user → copy → loan) in every code path means transactions can't wait on each other in a cycle, so **no deadlocks**.
- **Defence in depth:** the partial unique indexes from Phase 2 remain the final guarantee. Even a future bug in the locking code would produce a clean 409 via the constraint translator, never a double loan.

*Alternatives considered:*
| Approach | Why not chosen |
|---|---|
| Optimistic concurrency (`xmin` row version + retry) | Works, but under contention for a popular book most requests fail and retry. The losers need retry loops |
| `SERIALIZABLE` isolation | Correct, but aborts whole transactions on conflict and needs retry logic everywhere |
| Application-level `lock`/mutex | Breaks as soon as there are 2 API instances |
| Only the unique index | Correct, but every race surfaces as a constraint error after doing all the work. Locks make the normal path clean and the index the backstop |

### 4.2 Raw SQL where the ORM can't express it
EF Core has no API for `FOR UPDATE [SKIP LOCKED]`, so `LoanRepository` uses `FromSqlInterpolated`. It is **still parameterized**: `{bookId}` becomes `@p0`. The query isn't composed with further LINQ, because PostgreSQL rejects `FOR UPDATE` inside a wrapping subquery. So soft-delete filtering is written into the SQL and `IgnoreQueryFilters()` is used. *The repository is exactly where this SQL belongs:* services stay database-agnostic and unit-testable.

### 4.3 The domain still guards the state machine
`Loan.Open` calls `BookCopy.MarkOnLoan()` (throws unless the copy is Available). `Loan.Return` checks `Active` and calls `MarkReturned()`. Locks guarantee *who* gets to run the code, and the domain guarantees *what* the code is allowed to do.

### 4.4 Privacy: 404 instead of 403
A member requesting someone else's loan gets **404**, so loan ids can't be probed. Staff see everything.

### 4.5 Self-borrow vs desk assignment
- **Members** pick a *title*, and the system chooses the copy (lowest id). They don't care which physical item they get.
- **Librarians** hold a physical copy and scan its *barcode* (matched case-insensitively), so the loan must reference exactly that copy.
- Staff can't use the self-borrow endpoint (403); they use the desk endpoint for anyone, including themselves.

### 4.6 Configurable policy
`LoanPolicyOptions` (`LoanPolicy:LoanPeriodDays`, `LoanPolicy:MaxActiveLoansPerUser`) are validated at startup. Tests set the limit to 3.

## 5. Verification
| Check | Result |
|---|---|
| Unit tests (+11 `LoanService` tests with a `FakeTimeProvider`) | ✅ 68 |
| Integration tests (+15 borrow/return, +4 concurrency) | ✅ 93 |
| **Concurrency tests** run 5 extra times | ✅ 5/5 stable |

**Concurrency tests:**
1. **20 members race for the last copy:** exactly 1 × 201 and 19 × 409, and the database has exactly 1 open loan.
2. **10 librarians assign the same copy to 10 different members:** exactly 1 succeeds.
3. **One member "double-clicks" 8 times on a title with 5 free copies:** exactly 1 loan.
4. **6 parallel returns of the same loan** (member and librarian mixed): exactly 1 × 200 and 5 × 409.

**Functional tests:** borrow updates availability; none available → 409; unknown book → 404; duplicate title → 409; limit → 409; assign by lowercase barcode; assign a copy on loan → 409; inactive user → 409; copyId XOR barcode → 400; role rules (member can't assign, staff can't self-borrow); return frees the copy and the title can be re-borrowed; double return → 409; stranger gets 404 but the librarian can return; deleting a book is blocked by an active loan but works after return, and history survives; DB state is consistent.

## 6. What you learned
- Race conditions, and why "check then act" in application code isn't enough.
- Pessimistic locking: `FOR UPDATE`, `SKIP LOCKED`, lock ordering against deadlocks.
- Transactions as the unit of consistency; combining locks with constraints for defence in depth.
- Writing honest concurrency tests: a start barrier, many parallel clients, assertions on the database.
- Unit-testing time-based rules with `FakeTimeProvider`.

## 7. How this connects
- **From Phase 2:** the partial unique indexes and the composite FK are the final safety net here.
- **From Phase 4:** `IUnitOfWork.ExecuteInTransactionAsync` and `ICurrentUser` power the transactions and ownership rules.
- **From Phase 5:** copies' `OnLoan` status blocks deleting and editing them.
- **To Phase 8:** every loan row is a transaction-history entry; `LoanRepository.SearchAsync` and `LoanDto` are already in place.
