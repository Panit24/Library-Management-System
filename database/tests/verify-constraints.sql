-- =====================================================================================
-- Database integrity checks (run against a seeded database; changes are ROLLED BACK).
-- Each block attempts something the schema must forbid and PASSES only if PostgreSQL
-- rejects it with the expected error. Run:  psql -v ON_ERROR_STOP=1 -f verify-constraints.sql
-- The xUnit database tests in Phase 10 automate the same checks.
-- =====================================================================================
BEGIN;

CREATE OR REPLACE FUNCTION pg_temp.expect_failure(test_name text, stmt text, expected_sqlstate text)
RETURNS void LANGUAGE plpgsql AS $$
BEGIN
  EXECUTE stmt;
  RAISE EXCEPTION 'FAIL: % — statement succeeded but should have been rejected', test_name;
EXCEPTION
  WHEN OTHERS THEN
    IF SQLSTATE = expected_sqlstate THEN
      RAISE NOTICE 'PASS: % (% %)', test_name, SQLSTATE, SQLERRM;
    ELSIF SQLERRM LIKE 'FAIL:%' THEN
      RAISE;
    ELSE
      RAISE EXCEPTION 'FAIL: % — expected SQLSTATE %, got % (%)', test_name, expected_sqlstate, SQLSTATE, SQLERRM;
    END IF;
END $$;

-- 23505 unique_violation | 23514 check_violation | 23503 foreign_key_violation

-- 1. A copy that already has an open loan cannot get a second one (Dune #1 is on loan to Alice).
SELECT pg_temp.expect_failure('one active loan per copy',
  $q$INSERT INTO loans (copy_id, book_id, borrower_id, issued_by_id, borrowed_at, due_at, status)
     SELECT c.id, c.book_id, u.id, u.id, now(), now() + interval '14 days', 'Active'
     FROM book_copies c, users u WHERE c.barcode = 'LIB-000001' AND u.email = 'bob@library.local'$q$,
  '23505');

-- 2. Alice already holds a Dune copy, so she cannot also borrow Dune #2 (duplicate active borrowing).
SELECT pg_temp.expect_failure('one active loan per user per title',
  $q$INSERT INTO loans (copy_id, book_id, borrower_id, issued_by_id, borrowed_at, due_at, status)
     SELECT c.id, c.book_id, u.id, u.id, now(), now() + interval '14 days', 'Active'
     FROM book_copies c, users u WHERE c.barcode = 'LIB-000002' AND u.email = 'alice@library.local'$q$,
  '23505');

-- 3. A loan's book_id must match its copy's book (composite foreign key).
SELECT pg_temp.expect_failure('loan book must match copy book',
  $q$INSERT INTO loans (copy_id, book_id, borrower_id, issued_by_id, borrowed_at, due_at, status)
     SELECT c.id, (SELECT id FROM books WHERE isbn = '9780547928227'), u.id, u.id, now(), now() + interval '1 day', 'Active'
     FROM book_copies c, users u WHERE c.barcode = 'LIB-000003' AND u.email = 'bob@library.local'$q$,
  '23503');

-- 4. "Returned" status without a return date is inconsistent.
SELECT pg_temp.expect_failure('returned loan needs returned_at',
  $q$UPDATE loans SET status = 'Returned'
     WHERE copy_id = (SELECT id FROM book_copies WHERE barcode = 'LIB-000001') AND returned_at IS NULL$q$,
  '23514');

-- 5. Due date must be after the borrow date.
SELECT pg_temp.expect_failure('due_at after borrowed_at',
  $q$UPDATE loans SET due_at = borrowed_at - interval '1 day'
     WHERE copy_id = (SELECT id FROM book_copies WHERE barcode = 'LIB-000001')$q$,
  '23514');

-- 6. Loan history cannot be destroyed by deleting a user.
SELECT pg_temp.expect_failure('cannot delete a user with loans',
  $q$DELETE FROM users WHERE email = 'alice@library.local'$q$,
  '23503');

-- 7. Copy status must be one of the known values.
SELECT pg_temp.expect_failure('copy status check',
  $q$UPDATE book_copies SET status = 'Borrowed' WHERE barcode = 'LIB-000002'$q$,
  '23514');

-- 8. ISBN must be stored normalized (digits only, no hyphens).
SELECT pg_temp.expect_failure('isbn format check',
  $q$UPDATE books SET isbn = '978-044117271' WHERE isbn = '9780441172719'$q$,
  '23514');

-- 9. Two active books cannot share an ISBN.
SELECT pg_temp.expect_failure('unique isbn among active books',
  $q$INSERT INTO books (isbn, title, publisher_id, publication_year, created_at, updated_at)
     SELECT '9780441172719', 'Dune (duplicate)', id, 1965, now(), now() FROM publishers LIMIT 1$q$,
  '23505');

-- 10. Emails are unique case-insensitively (citext).
SELECT pg_temp.expect_failure('email unique, case-insensitive',
  $q$INSERT INTO users (email, password_hash, first_name, last_name, role_id, created_at, updated_at)
     VALUES ('ALICE@Library.Local', 'x', 'A', 'J', 3, now(), now())$q$,
  '23505');

-- 11. A book cannot have two "primary" authors. The constraint is DEFERRABLE (checked at commit),
--     so force immediate checking to observe the violation inside this test transaction.
SET CONSTRAINTS ux_book_authors_book_order IMMEDIATE;
SELECT pg_temp.expect_failure('unique author order per book',
  $q$INSERT INTO book_authors (book_id, author_id, author_order)
     SELECT b.id, a.id, 1 FROM books b, authors a WHERE b.isbn = '9780441172719' AND a.last_name = 'Gibson'$q$,
  '23505');

-- 12. Positive check: after the copy is returned, it CAN be borrowed again (partial index frees it).
DO $$
DECLARE v_copy bigint; v_book bigint; v_bob bigint; v_lib bigint;
BEGIN
  SELECT id, book_id INTO v_copy, v_book FROM book_copies WHERE barcode = 'LIB-000001';
  SELECT id INTO v_bob FROM users WHERE email = 'bob@library.local';
  SELECT id INTO v_lib FROM users WHERE email = 'librarian@library.local';
  UPDATE loans SET status = 'Returned', returned_at = now(), returned_to_id = v_lib
   WHERE copy_id = v_copy AND returned_at IS NULL;
  INSERT INTO loans (copy_id, book_id, borrower_id, issued_by_id, borrowed_at, due_at, status)
  VALUES (v_copy, v_book, v_bob, v_lib, now(), now() + interval '14 days', 'Active');
  RAISE NOTICE 'PASS: returned copy can be borrowed again';
END $$;

ROLLBACK;
