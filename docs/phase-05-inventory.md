# Phase 5: Book Inventory Management

**Status:** complete

## 1. Objective
Let librarians manage the catalog:
- **Titles:** ISBN, title, authors, publisher, year, categories.
- **Physical copies:** barcode, shelf/location, availability status.
- **Reference data:** authors, publishers, categories, shelves.

Any signed-in user can read; only staff can change anything.

## 2. Endpoints
| Method & path | Access | Notes |
|---|---|---|
| GET `/api/v1/books/{id}` | Any user | Details: authors (primary first), categories, copies with shelf, **derived** availability |
| POST `/api/v1/books` | Staff | Create a title, optionally with its first copies → 201 |
| PUT `/api/v1/books/{id}` | Staff | Update details, re-order authors, replace categories |
| DELETE `/api/v1/books/{id}` | Staff | **Soft** delete → 204; 409 while a copy is on loan |
| POST `/api/v1/books/{id}/copies` | Staff | Add a physical copy (barcode, shelf) |
| PUT `/api/v1/copies/{id}` | Staff | Move shelf; set Available / Maintenance / Lost (never OnLoan) |
| DELETE `/api/v1/copies/{id}` | Staff | Soft-withdraw a copy; 409 while on loan |
| GET/POST/PUT/DELETE `/api/v1/{authors,publishers,categories,shelves}` | GET: any user · write: staff | Deleting one still in use → 409 |

## 3. Files
- **Application/Catalog:** `BookService`, four lookup services, DTOs, validators, `IBookRepository`. Shared: `ILookupRepository<T>`, `ValidationFailures`.
- **Infrastructure:** `BookRepository` (aggregate loading + details projection), generic `LookupRepository<T>` registered as an **open generic**, migration `AuthorOrderDeferrableUnique`.
- **Domain:** `Book.SetAuthors` / `SetCategories` now *reconcile* lists; `BookAuthor.ChangeOrder`.
- **Api:** `BooksController`, `CopiesController`, and the `Authors`, `Publishers`, `Categories` and `Shelves` controllers.

## 4. Design decisions

### 4.1 Where the Repository pattern earns its keep
| Data | Abstraction | Why |
|---|---|---|
| Book aggregate (title + authors + categories + copies) | `IBookRepository` with intent-revealing methods | Loading the aggregate correctly (includes, split query) and the details projection are real knowledge worth encapsulating |
| Authors / publishers / categories / shelves | **One generic** `ILookupRepository<T>` | Identical needs (get, list, add, remove); four copies would be pure duplication |
| — | *No* generic repository for everything | Would hide EF's power (projections, includes) and add nothing over `DbSet<T>` |

The four lookup **services** are deliberately separate and explicit. A generic CRUD service would save about 100 lines but make every future special case (slug generation, custom ordering) awkward.

### 4.2 Let the database decide uniqueness and "in use"
There is no "does this ISBN exist?" query before inserting. The `ux_books_isbn_active` unique index rejects duplicates and the unit of work translates that into **409 "A book with this ISBN already exists."**. Likewise, deleting a category used by a book hits the FK `RESTRICT` and becomes **409 "still in use"**. This is *race-free*: a check-then-insert has a gap between the check and the insert in which another request can slip through.

What the service *does* check up front is **references in the request body** (publisher, author, category and shelf ids). It reports them as **400 with a field error** ("Unknown author id(s): 999999"), because a bad reference is a client input error, not a state conflict.

### 4.3 ISBN normalization
`978-0-441-17271-9` and `9780441172719` are the same book. The domain validates the checksum and stores digits only, so the UNIQUE index catches duplicates typed in different formats (covered by a test).

### 4.4 Re-ordering authors: two subtle bugs avoided
1. **ORM identity conflict.** "Clear the list and re-add" would make EF delete *and* insert a `BookAuthor` with the same key `(book_id, author_id)` in one unit of work. The domain now **reconciles**: it keeps existing links, changes only `AuthorOrder`, and adds or removes the difference. The same applies to categories.
2. **Transient unique violation.** Swapping authors 1↔2 executes `UPDATE order=2` while the other row still has order 2. A normal UNIQUE constraint fails *mid-transaction*. The constraint `ux_book_authors_book_order` is now `DEFERRABLE INITIALLY DEFERRED`, so PostgreSQL checks it **at COMMIT**. EF Core can't model deferrable constraints, so the migration adds it with hand-written SQL. *Lesson: an ORM covers 95%; know when to drop to SQL.*

### 4.5 Soft delete in practice
Deleting a title sets `deleted_at` on the book **and all its copies**. The global query filter hides them, so GET returns 404, while loans keep pointing at the rows. The ISBN can be catalogued again because uniqueness only applies to `deleted_at IS NULL` rows. The domain refuses to delete while a copy is on loan.

### 4.6 Status rules
`OnLoan` can only be reached by **borrowing** (Phase 7). The validator rejects it in a copy update (400), and the domain refuses manual changes to a copy that is on loan (409). Title availability is **derived**: `Available` if at least one copy is `Available`.

### 4.7 Read models via projection
`GetDetailsAsync` projects directly to `BookDetailsDto`, with ordered authors, categories, copy counts and copies with shelf codes, all in one round trip. Writes load the tracked aggregate with `AsSplitQuery()`, because three collection includes in one JOIN would produce a cartesian product.

## 5. Verification
| Check | Result |
|---|---|
| Unit tests | ✅ 48 (+ author reorder reconciliation) |
| Integration tests | ✅ 48 (+ create with copies, member read-only, 400 field errors, hyphenated duplicate ISBN → 409, author swap + category replace, add/move/maintenance copies, OnLoan rejected, unavailable title, on-loan delete/edit → 409, soft delete + re-catalogue, slug generation, case-insensitive duplicate category, in-use delete → 409, author/shelf update) |
| `database/tests/verify-constraints.sql` (updated for the deferrable constraint) | ✅ 12/12 |

## 6. What you learned
- Aggregates and why they're loaded and saved as a unit.
- Pragmatic repositories: generic for trivial lookups, specific for aggregates.
- Race-free uniqueness via constraints, vs. check-then-act.
- 400 (bad input) vs 404 (unknown resource in the URL) vs 409 (state conflict).
- EF Core collection reconciliation, deferrable constraints, split queries, projections.

## 7. How this connects
- **From Phase 4:** staff-only writes use `RequireStaff`; reads are covered by the fallback policy. The unit of work's constraint translation produces all the 409s.
- **To Phase 6:** `BookSummaryDto` and the trigram/B-tree indexes from Phase 2 are used by the search endpoint.
- **To Phase 7:** borrowing flips copies to `OnLoan`, which these endpoints already protect.
