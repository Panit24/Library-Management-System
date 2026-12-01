# Phase 6: Search, Filtering, Pagination & Sorting

**Status:** complete

## 1. Objective
A **server-side** catalog search that supports:
- Text search by title, author and ISBN.
- **Multi-select boolean category filters:** OR, AND and NOT.
- **Multiple availability statuses.**
- **Alphabetical sorting** by title and by author last name or full name, A–Z and Z–A.
- **Pagination.**

All filtering logic runs in PostgreSQL. Nothing is filtered in the browser.

## 2. The endpoint
`GET /api/v1/books` (any signed-in user)

| Parameter | Meaning |
|---|---|
| `q` | free text: title **or** author name **or** ISBN |
| `title`, `author`, `isbn` | field-specific "contains" (ISBN ignores hyphens) |
| `categoriesAny=1&categoriesAny=2` | **OR**: in at least one |
| `categoriesAll=2&categoriesAll=3` | **AND**: in all of them (e.g. *Sci-Fi AND Fantasy*) |
| `categoriesExclude=8` | **NOT**: in none of them |
| `statuses=Available&statuses=OnLoan` | **OR**: at least one copy has one of these statuses |
| `sort` | `title_asc` (default), `title_desc`, `author_last_asc`, `author_last_desc`, `author_full_asc`, `author_full_desc` |
| `page`, `pageSize` | 1-based page; page size 1–100 (default 20) |

Groups are combined with **AND**:
```
text AND (ANY categoriesAny) AND (ALL categoriesAll) AND NOT (ANY categoriesExclude) AND (ANY statuses)
```
Response: `{ items: BookSummaryDto[], page, pageSize, totalCount, totalPages, hasNextPage, hasPreviousPage }`. Each item has authors in order, publisher, year, categories, `totalCopies`, `availableCopies` and `availability`.

## 3. Files
- `Application/Catalog/BookSearchCriteria.cs`: request record, sort parsing, validator.
- `Infrastructure/Persistence/Repositories/BookRepository.Search.cs`: query composition, sorting, projection (a `partial` class kept beside `BookRepository.cs`).
- `Api/Controllers/BooksController.cs`: `GET /books`.

## 4. Design decisions

### 4.1 Compose one IQueryable, let PostgreSQL do the work
Each filter adds a `Where` only when the parameter is present, and EF Core translates the whole chain into one SQL statement. This is the real SQL captured from the running API for *Fantasy NOT Children, Available*:
```sql
SELECT count(*)::int
FROM books AS b
WHERE b.deleted_at IS NULL
  AND EXISTS (SELECT 1 FROM book_categories b0 JOIN categories c ON b0.category_id = c.id
              WHERE b.id = b0.book_id AND c.id = ANY (@__any_0))            -- OR
  AND NOT EXISTS (SELECT 1 FROM book_categories b1 JOIN categories c0 ON b1.category_id = c0.id
              WHERE b.id = b1.book_id AND c0.id = ANY (@__excluded_1))      -- NOT
  AND EXISTS (SELECT 1 FROM book_copies b2
              WHERE b2.deleted_at IS NULL AND b.id = b2.book_id AND b2.status = ANY (@__statuses_2))
```
**AND across categories** is expressed as "the number of matching categories equals the number requested":
`(SELECT count(*) … WHERE c.id = ANY(@all)) = @required`. That's one subquery, however many categories are selected.

### 4.2 Security: injection-proof by construction
- Every user value becomes a **bind parameter** (`@__any_0`, …). No SQL is concatenated.
- LIKE wildcards in user text are **escaped** (`%` → `\%`, `_` → `\_`), so searching for `%` finds a literal percent sign. It does *not* match everything (there's a test for this).
- `sort` is a **whitelist** mapped to compiled expressions. A column name from the URL never reaches SQL.
- Inputs are length-limited, and filter lists are capped at 50 ids, so huge `ANY` arrays can't be used for DoS.

### 4.3 Sorting that is correct everywhere: explicit ICU collation
Your local database uses the `C` collation, which sorts by byte value: `Dune | Zebra | apple | earthsea`. Alpine-based containers behave similarly, while Debian images use `en_US`. To get the same, *correct* A–Z order everywhere, sort keys use `EF.Functions.Collate(x, "und-x-icu")`, which becomes `ORDER BY title COLLATE "und-x-icu"`: `apple | Dune | earthsea | Zebra`.
- *Trade-off:* an ORDER BY with an explicit collation can't use the default-collation B-tree index on `title`. At library scale the sort happens after filtering and is cheap. A collated expression index is the upgrade path if needed.
- *Housekeeping (local machine only):* PostgreSQL warns that the ICU library was upgraded by Homebrew. Fix it with `ALTER COLLATION pg_catalog."und-x-icu" REFRESH VERSION;` (and reindex any collated indexes).

### 4.4 Author sorting uses the *primary* author
Books can have several authors (A1), so "sort by author" needs a single value per book: the author with `author_order = 1`.
- **Last name:** `last_name`, then `first_name`.
- **Full name:** `first_name || ' ' || last_name`. Single-name authors such as "Homer" use only the last name, so there's no leading space to throw the order off.

### 4.5 Stable pagination
Every sort ends with a **unique tiebreaker** (`id`). Without one, rows with equal titles can swap places between page requests, and a user would see an item twice or never. A test reads all pages and checks they are disjoint.
- *Offset pagination* (`OFFSET/LIMIT` + `COUNT(*)`) was chosen because the UI shows page numbers.
- *Alternative:* keyset/"seek" pagination (`WHERE (title, id) > (@lastTitle, @lastId)`) is faster for deep pages, but it can't jump to page N.

### 4.6 Availability filter semantics (A16)
`statuses=Available` means "**at least one copy** is Available". For titles this matches how patrons think: "can I get this book?". A title with one copy available and one on loan matches *both* `Available` and `OnLoan`.

### 4.7 Validation before querying
These cases return 400 ProblemDetails instead of a confusing empty result:
- an unknown sort or status
- page < 1, or pageSize outside 1–100
- non-positive ids
- a category that is both included and excluded

### 4.8 Query shape
Results are projected straight to `BookSummaryDto`, reading only the columns needed, with authors and categories as small nested collections. `QuerySplittingBehavior.SingleQuery` is now explicit. For a page of 20 rows with a few authors and categories each, one round trip beats several. Aggregate loads with three collection includes opt into `AsSplitQuery()`.

## 5. Verification
| Check | Result |
|---|---|
| Unit tests (+ criteria validator, sort parsing) | ✅ 57 |
| Integration tests (+ 26 search tests on a fixed dataset) | ✅ 74 |

The search tests cover:
- AND, OR and NOT; single and multiple statuses; combined groups
- author partial, full-name and single-name matches; title; hyphenated partial ISBN
- all 6 sort orders, including case-insensitive title order
- disjoint pages with correct metadata; summary fields
- SQL-injection and wildcard input treated as literal text
- invalid parameters → 400

Manual check against the seed data through the running API:
- *SciFi AND Fantasy* → `Dragonflight`.
- *Fantasy NOT Children, Available, by author last name* → McCaffrey, Pratchett, Rothfuss, Sanderson, Tolkien.
- Page 2 of 5, `title_desc` → correct.

## 6. What you learned
- Building dynamic queries safely with `IQueryable` composition.
- Expressing boolean set logic in SQL with `EXISTS`, `NOT EXISTS`, `= ANY(array)` and counting.
- Collations, and why "alphabetical" is environment-dependent unless made explicit.
- Deterministic ordering for pagination; offset vs keyset pagination.
- Reading the SQL your ORM generates; single vs split queries.

## 7. How this connects
- **From Phase 2:** trigram indexes serve `ILIKE '%…%'`, `ix_book_categories_category_id` serves the category subqueries, and `ix_book_copies_book_id_status` serves the status filter.
- **From Phase 5:** `BookSummaryDto` and the derived availability are reused.
- **To Phase 9:** the React filter panel maps 1:1 to these parameters and keeps them in the URL.
