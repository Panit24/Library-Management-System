# Entity Relationship Diagram

The source of truth for the schema is the EF Core model in
[`backend/src/Library.Infrastructure/Persistence`](../backend/src/Library.Infrastructure/Persistence).
Editable diagram for draw.io: [`erd.drawio`](erd.drawio).

[`database/schema.sql`](../database/schema.sql) is generated from it with `dotnet ef migrations script --idempotent`.

```mermaid
erDiagram
  roles ||--o{ users : "role_id"
  users ||--o{ loans : "borrower_id"
  users ||--o{ loans : "issued_by_id"
  users |o--o{ loans : "returned_to_id"
  publishers ||--o{ books : "publisher_id"
  books ||--|{ book_authors : "book_id"
  authors ||--o{ book_authors : "author_id"
  books ||--o{ book_categories : "book_id"
  categories ||--o{ book_categories : "category_id"
  books ||--o{ book_copies : "book_id"
  shelves ||--o{ book_copies : "shelf_id"
  book_copies ||--o{ loans : "(copy_id, book_id)"
  books ||--o{ loans : "book_id"

  roles {
    smallint id PK
    varchar name UK "Admin | Librarian | Member"
  }
  users {
    bigint id PK
    citext email UK
    varchar password_hash "BCrypt"
    varchar first_name
    varchar last_name
    smallint role_id FK
    boolean is_active
    timestamptz created_at
    timestamptz updated_at
  }
  authors {
    bigint id PK
    varchar first_name "nullable (single-name authors)"
    varchar last_name
  }
  publishers {
    bigint id PK
    citext name UK
  }
  categories {
    bigint id PK
    citext name UK
    varchar slug UK
  }
  shelves {
    bigint id PK
    varchar code UK "e.g. A-02"
    varchar name
    varchar floor
    varchar section
  }
  books {
    bigint id PK
    varchar isbn "UK among non-deleted; digits only"
    varchar title
    bigint publisher_id FK
    int publication_year
    varchar description
    timestamptz created_at
    timestamptz updated_at
    timestamptz deleted_at "soft delete"
  }
  book_authors {
    bigint book_id PK, FK
    bigint author_id PK, FK
    smallint author_order "1 = primary author; UK per book"
  }
  book_categories {
    bigint book_id PK, FK
    bigint category_id PK, FK
  }
  book_copies {
    bigint id PK
    bigint book_id FK
    varchar barcode "UK among non-deleted"
    bigint shelf_id FK
    varchar status "Available | OnLoan | Maintenance | Lost"
    date acquired_on
    timestamptz created_at
    timestamptz updated_at
    timestamptz deleted_at "soft delete"
  }
  loans {
    bigint id PK
    bigint copy_id FK "composite FK with book_id"
    bigint book_id FK "denormalized from copy"
    bigint borrower_id FK
    bigint issued_by_id FK
    bigint returned_to_id FK "nullable"
    timestamptz borrowed_at
    timestamptz due_at
    timestamptz returned_at "nullable"
    varchar status "Active | Returned"
  }
```

## Relationships

| Relationship | Cardinality | Why |
|---|---|---|
| roles → users | 1 : N | Each user has exactly one role, which drives RBAC. Roles are a table rather than an enum, so they are visible and joinable in SQL. |
| books ↔ authors | M : N via `book_authors` | Real books can have several authors. `author_order = 1` marks the **primary author** used for author sorting. |
| books ↔ categories | M : N via `book_categories` | Needed for multi-category filters such as *Science Fiction AND Fantasy* and *exclude Children*. |
| publishers → books | 1 : N | Publisher names are normalized into their own table. |
| books → book_copies | 1 : N | A **title** has many **physical copies**. Availability is tracked per copy. |
| shelves → book_copies | 1 : N | Location belongs to the physical copy, not the title. |
| book_copies → loans | 1 : N over time, **at most 1 open** | Every borrow/return cycle is one loan row. |
| users → loans | 1 : N (three roles) | `borrower_id` (who has it), `issued_by_id` (who lent it), `returned_to_id` (who processed the return). |

## Integrity rules enforced by the database

| Rule | Constraint |
|---|---|
| A copy has at most one open loan | `ux_loans_active_copy`: UNIQUE `(copy_id)` WHERE `returned_at IS NULL` |
| A user can't hold two copies of the same title at once | `ux_loans_active_borrower_book`: UNIQUE `(borrower_id, book_id)` WHERE `returned_at IS NULL` |
| A loan's `book_id` always matches its copy | composite FK `(copy_id, book_id) → book_copies(id, book_id)` |
| "Returned" ⇔ return recorded | `ck_loans_return_consistency` |
| Dates are sane | `ck_loans_due_after_borrow`, `ck_loans_returned_after_borrow` |
| History is never deleted | every FK from `loans` is `ON DELETE RESTRICT`; books and copies are soft-deleted |
| ISBN stored normalized and unique | `ck_books_isbn_format`, `ux_books_isbn_active` |
| Barcode unique | `ux_book_copies_barcode_active` |
| Case-insensitive unique email | `citext` + `ix_users_email` |
| One primary author per book | UNIQUE `(book_id, author_order)` |
| Valid enum values | `ck_book_copies_status`, `ck_loans_status`, `ck_categories_slug_format` |

You can verify every rule with [`database/tests/verify-constraints.sql`](../database/tests/verify-constraints.sql).

## Indexes for search and history

| Index | Serves |
|---|---|
| `ix_books_title_trgm`, `ix_books_isbn_trgm`, `ix_authors_last_name_trgm`, `ix_authors_first_name_trgm` (GIN, `pg_trgm`) | "contains" search (`ILIKE '%term%'`) on title, ISBN and author |
| `ix_books_title`, `ix_authors_last_name_first_name` (B-tree) | Sorting by title and by author name |
| `ix_book_categories_category_id` | Category filters (AND / OR / NOT) |
| `ix_book_copies_book_id_status` | Availability counts and the status filter |
| `ix_loans_borrower_id_borrowed_at`, `ix_loans_borrowed_at`, `ix_loans_status_due_at` | Personal history, full history, active/overdue lists |
| An index on every FK column | Joins, and fast `RESTRICT` checks |
