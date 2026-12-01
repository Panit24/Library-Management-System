-- =====================================================================================
-- Library Management System — DEVELOPMENT / DEMO SEED DATA
-- -------------------------------------------------------------------------------------
-- * Run AFTER the schema exists (EF Core migration or database/schema.sql).
-- * Idempotent: safe to run many times. Rows are matched by NATURAL keys (email, slug,
--   ISBN, barcode...) instead of hard-coded ids, and conflicts are ignored.
-- * Roles are NOT seeded here: they are reference data inserted by the migration itself.
-- * Demo passwords below are for local development ONLY — never use them in production.
--     admin@library.local      Admin123!       (Admin)
--     librarian@library.local  Librarian123!   (Librarian)
--     alice@library.local      Member123!      (Member)
--     bob@library.local        Member123!      (Member)
-- =====================================================================================

BEGIN;

-- ---------------------------------------------------------------- users (BCrypt, cost 12)
INSERT INTO users (email, password_hash, first_name, last_name, role_id, is_active, created_at, updated_at)
VALUES
  ('admin@library.local',     '$2a$12$PkgmDH/2NjhXBfH0Q6DZ/Ooz.FBzTksapQiheuPSE8JWwih.ZAFGa', 'Ada',    'Admin',     1, TRUE, now(), now()),
  ('librarian@library.local', '$2a$12$2t9evIqhWyw3UBOSNhg3nOian1f00BLh1iYzpBW9ftyZnDNPoIFi.', 'Liam',   'Librarian', 2, TRUE, now(), now()),
  ('alice@library.local',     '$2a$12$He9aqZpz/wwa/PCyvn5GEe/6K65XGyEAs9X6.WxlJFf7ueFmTTpxW', 'Alice',  'Johnson',   3, TRUE, now(), now()),
  ('bob@library.local',       '$2a$12$stnESKB3XFpl9WY3zFCK9u/302MArnSh.3ujlqcsblO/Hxh00Vy6G', 'Bob',    'Smith',     3, TRUE, now(), now())
ON CONFLICT (email) DO NOTHING;

-- ---------------------------------------------------------------- categories
INSERT INTO categories (name, slug)
VALUES
  ('Fiction',         'fiction'),
  ('Science Fiction', 'science-fiction'),
  ('Fantasy',         'fantasy'),
  ('Mystery',         'mystery'),
  ('Non-Fiction',     'non-fiction'),
  ('History',         'history'),
  ('Programming',     'programming'),
  ('Children',        'children')
ON CONFLICT (slug) DO NOTHING;

-- ---------------------------------------------------------------- shelves
INSERT INTO shelves (code, name, floor, section)
VALUES
  ('A-01', 'General Fiction',            '1', 'Fiction'),
  ('A-02', 'Science Fiction & Fantasy',  '1', 'Fiction'),
  ('B-01', 'Mystery & Crime',            '1', 'Fiction'),
  ('C-01', 'History & Non-Fiction',      '2', 'Non-Fiction'),
  ('D-01', 'Computing',                  '2', 'Technology'),
  ('K-01', 'Children''s Corner',         'G', 'Children')
ON CONFLICT (code) DO NOTHING;

-- ---------------------------------------------------------------- publishers
INSERT INTO publishers (name)
VALUES
  ('Ace Books'), ('Houghton Mifflin Harcourt'), ('William Morrow'), ('Del Rey'), ('Bantam Spectra'),
  ('Penguin Classics'), ('Harper'), ('Prentice Hall'), ('Addison-Wesley'), ('Tor Books'),
  ('DAW Books'), ('W. W. Norton'), ('Crown')
ON CONFLICT (name) DO NOTHING;

-- ---------------------------------------------------------------- authors (no natural unique key → NOT EXISTS)
INSERT INTO authors (first_name, last_name)
SELECT v.first_name, v.last_name
FROM (VALUES
  ('Frank', 'Herbert'), ('William', 'Gibson'), ('J.R.R.', 'Tolkien'), ('Ursula K.', 'Le Guin'),
  ('Terry', 'Pratchett'), ('Neil', 'Gaiman'), ('Douglas', 'Adams'), ('Isaac', 'Asimov'),
  ('Agatha', 'Christie'), ('Arthur Conan', 'Doyle'), ('Yuval Noah', 'Harari'), ('Robert C.', 'Martin'),
  ('Erich', 'Gamma'), ('Richard', 'Helm'), ('Ralph', 'Johnson'), ('John', 'Vlissides'),
  ('Eric', 'Evans'), ('David', 'Thomas'), ('Andrew', 'Hunt'), ('Orson Scott', 'Card'),
  ('Patrick', 'Rothfuss'), ('Brandon', 'Sanderson'), ('Jared', 'Diamond'), ('Gillian', 'Flynn'),
  ('Andy', 'Weir'), ('Anne', 'McCaffrey')
) AS v(first_name, last_name)
WHERE NOT EXISTS (
  SELECT 1 FROM authors a WHERE a.last_name = v.last_name AND a.first_name IS NOT DISTINCT FROM v.first_name
);

-- ---------------------------------------------------------------- books (titles)
INSERT INTO books (isbn, title, publisher_id, publication_year, description, created_at, updated_at)
SELECT v.isbn, v.title, p.id, v.publication_year, v.description, now(), now()
FROM (VALUES
  ('9780441172719', 'Dune',                                     'Ace Books',                 1965, 'Politics, religion and ecology on the desert planet Arrakis.'),
  ('9780441569595', 'Neuromancer',                              'Ace Books',                 1984, 'The novel that defined cyberpunk.'),
  ('9780547928227', 'The Hobbit',                               'Houghton Mifflin Harcourt', 1937, 'Bilbo Baggins'' unexpected journey.'),
  ('9780547928210', 'The Fellowship of the Ring',               'Houghton Mifflin Harcourt', 1954, 'Part one of The Lord of the Rings.'),
  ('9780547773742', 'A Wizard of Earthsea',                     'Houghton Mifflin Harcourt', 1968, 'A young wizard confronts the shadow he unleashed.'),
  ('9780441478125', 'The Left Hand of Darkness',                'Ace Books',                 1969, 'An envoy on the ice world of Gethen.'),
  ('9780060853983', 'Good Omens',                               'William Morrow',            1990, 'An angel and a demon try to avert the apocalypse.'),
  ('9780345391803', 'The Hitchhiker''s Guide to the Galaxy',    'Del Rey',                   1979, 'Don''t panic.'),
  ('9780553293357', 'Foundation',                               'Bantam Spectra',            1951, 'Psychohistory and the fall of the Galactic Empire.'),
  ('9780062073563', 'The Murder of Roger Ackroyd',              'William Morrow',            1926, 'A Hercule Poirot mystery.'),
  ('9780140437867', 'The Hound of the Baskervilles',            'Penguin Classics',          1902, 'Sherlock Holmes on Dartmoor.'),
  ('9780062316097', 'Sapiens: A Brief History of Humankind',    'Harper',                    2015, 'How Homo sapiens came to dominate the world.'),
  ('9780132350884', 'Clean Code',                               'Prentice Hall',             2008, 'A handbook of agile software craftsmanship.'),
  ('9780201633610', 'Design Patterns',                          'Addison-Wesley',            1994, 'Elements of reusable object-oriented software.'),
  ('9780321125217', 'Domain-Driven Design',                     'Addison-Wesley',            2003, 'Tackling complexity in the heart of software.'),
  ('9780135957059', 'The Pragmatic Programmer',                 'Addison-Wesley',            2019, '20th anniversary edition.'),
  ('9780812550702', 'Ender''s Game',                            'Tor Books',                 1985, 'A child genius trained for interstellar war.'),
  ('9780756404741', 'The Name of the Wind',                     'DAW Books',                 2007, 'The Kingkiller Chronicle, day one.'),
  ('9780765311788', 'Mistborn: The Final Empire',               'Tor Books',                 2006, 'A heist story in a world of ash and mists.'),
  ('9780393317558', 'Guns, Germs, and Steel',                   'W. W. Norton',              1997, 'The fates of human societies.'),
  ('9780307588371', 'Gone Girl',                                'Crown',                     2012, 'A marriage gone terribly wrong.'),
  ('9780553418026', 'The Martian',                              'Crown',                     2014, 'Stranded on Mars, with science.'),
  ('9780345335463', 'Dragonflight',                             'Del Rey',                   1968, 'Dragons and their riders on the planet Pern.')
) AS v(isbn, title, publisher, publication_year, description)
JOIN publishers p ON p.name = v.publisher
ON CONFLICT (isbn) WHERE deleted_at IS NULL DO NOTHING;

-- ---------------------------------------------------------------- book_authors (order 1 = primary author)
INSERT INTO book_authors (book_id, author_id, author_order)
SELECT b.id, a.id, v.author_order
FROM (VALUES
  ('9780441172719', 'Frank', 'Herbert', 1),
  ('9780441569595', 'William', 'Gibson', 1),
  ('9780547928227', 'J.R.R.', 'Tolkien', 1),
  ('9780547928210', 'J.R.R.', 'Tolkien', 1),
  ('9780547773742', 'Ursula K.', 'Le Guin', 1),
  ('9780441478125', 'Ursula K.', 'Le Guin', 1),
  ('9780060853983', 'Terry', 'Pratchett', 1),
  ('9780060853983', 'Neil', 'Gaiman', 2),
  ('9780345391803', 'Douglas', 'Adams', 1),
  ('9780553293357', 'Isaac', 'Asimov', 1),
  ('9780062073563', 'Agatha', 'Christie', 1),
  ('9780140437867', 'Arthur Conan', 'Doyle', 1),
  ('9780062316097', 'Yuval Noah', 'Harari', 1),
  ('9780132350884', 'Robert C.', 'Martin', 1),
  ('9780201633610', 'Erich', 'Gamma', 1),
  ('9780201633610', 'Richard', 'Helm', 2),
  ('9780201633610', 'Ralph', 'Johnson', 3),
  ('9780201633610', 'John', 'Vlissides', 4),
  ('9780321125217', 'Eric', 'Evans', 1),
  ('9780135957059', 'David', 'Thomas', 1),
  ('9780135957059', 'Andrew', 'Hunt', 2),
  ('9780812550702', 'Orson Scott', 'Card', 1),
  ('9780756404741', 'Patrick', 'Rothfuss', 1),
  ('9780765311788', 'Brandon', 'Sanderson', 1),
  ('9780393317558', 'Jared', 'Diamond', 1),
  ('9780307588371', 'Gillian', 'Flynn', 1),
  ('9780553418026', 'Andy', 'Weir', 1),
  ('9780345335463', 'Anne', 'McCaffrey', 1)
) AS v(isbn, first_name, last_name, author_order)
JOIN books b   ON b.isbn = v.isbn AND b.deleted_at IS NULL
JOIN authors a ON a.last_name = v.last_name AND a.first_name IS NOT DISTINCT FROM v.first_name
-- Explicit conflict target (the primary key): PostgreSQL cannot use the DEFERRABLE constraint
-- ux_book_authors_book_order as an ON CONFLICT arbiter, so a bare "ON CONFLICT DO NOTHING" fails here.
ON CONFLICT (book_id, author_id) DO NOTHING;

-- ---------------------------------------------------------------- book_categories (many-to-many)
-- Designed so the advanced filters have interesting cases, e.g.
--   Science Fiction AND Fantasy  -> Dragonflight
--   Fantasy NOT Children         -> excludes The Hobbit / A Wizard of Earthsea
INSERT INTO book_categories (book_id, category_id)
SELECT b.id, c.id
FROM (VALUES
  ('9780441172719', 'science-fiction'), ('9780441172719', 'fiction'),
  ('9780441569595', 'science-fiction'), ('9780441569595', 'fiction'),
  ('9780547928227', 'fantasy'),         ('9780547928227', 'children'),  ('9780547928227', 'fiction'),
  ('9780547928210', 'fantasy'),         ('9780547928210', 'fiction'),
  ('9780547773742', 'fantasy'),         ('9780547773742', 'children'),
  ('9780441478125', 'science-fiction'), ('9780441478125', 'fiction'),
  ('9780060853983', 'fantasy'),         ('9780060853983', 'fiction'),
  ('9780345391803', 'science-fiction'), ('9780345391803', 'fiction'),
  ('9780553293357', 'science-fiction'),
  ('9780062073563', 'mystery'),         ('9780062073563', 'fiction'),
  ('9780140437867', 'mystery'),         ('9780140437867', 'fiction'),
  ('9780062316097', 'history'),         ('9780062316097', 'non-fiction'),
  ('9780132350884', 'programming'),     ('9780132350884', 'non-fiction'),
  ('9780201633610', 'programming'),     ('9780201633610', 'non-fiction'),
  ('9780321125217', 'programming'),     ('9780321125217', 'non-fiction'),
  ('9780135957059', 'programming'),     ('9780135957059', 'non-fiction'),
  ('9780812550702', 'science-fiction'), ('9780812550702', 'fiction'),
  ('9780756404741', 'fantasy'),         ('9780756404741', 'fiction'),
  ('9780765311788', 'fantasy'),         ('9780765311788', 'fiction'),
  ('9780393317558', 'history'),         ('9780393317558', 'non-fiction'),
  ('9780307588371', 'mystery'),         ('9780307588371', 'fiction'),
  ('9780553418026', 'science-fiction'), ('9780553418026', 'fiction'),
  ('9780345335463', 'science-fiction'), ('9780345335463', 'fantasy')
) AS v(isbn, slug)
JOIN books b      ON b.isbn = v.isbn AND b.deleted_at IS NULL
JOIN categories c ON c.slug = v.slug
ON CONFLICT (book_id, category_id) DO NOTHING;

-- ---------------------------------------------------------------- book_copies (physical items)
-- Statuses are consistent with the loans below: every 'OnLoan' copy has exactly one active loan.
INSERT INTO book_copies (book_id, barcode, shelf_id, status, acquired_on, created_at, updated_at)
SELECT b.id, v.barcode, s.id, v.status, v.acquired_on::date, now(), now()
FROM (VALUES
  ('LIB-000001', '9780441172719', 'A-02', 'OnLoan',      '2023-01-10'),  -- Dune #1   (Alice, active)
  ('LIB-000002', '9780441172719', 'A-02', 'Available',   '2023-01-10'),  -- Dune #2
  ('LIB-000003', '9780441569595', 'A-02', 'Available',   '2023-02-01'),
  ('LIB-000004', '9780547928227', 'K-01', 'Available',   '2022-11-05'),  -- The Hobbit (returned loan)
  ('LIB-000005', '9780547928227', 'K-01', 'Maintenance', '2022-11-05'),
  ('LIB-000006', '9780547928210', 'A-02', 'Available',   '2022-11-05'),
  ('LIB-000007', '9780547773742', 'K-01', 'Available',   '2023-03-15'),
  ('LIB-000008', '9780441478125', 'A-02', 'Available',   '2023-03-15'),
  ('LIB-000009', '9780060853983', 'A-01', 'Available',   '2023-04-20'),
  ('LIB-000010', '9780345391803', 'A-02', 'OnLoan',      '2023-04-20'),  -- Hitchhiker's only copy (Bob, active) -> title unavailable
  ('LIB-000011', '9780553293357', 'A-02', 'Available',   '2023-05-02'),
  ('LIB-000012', '9780553293357', 'A-02', 'Lost',        '2021-05-02'),
  ('LIB-000013', '9780062073563', 'B-01', 'Available',   '2023-06-11'),
  ('LIB-000014', '9780140437867', 'B-01', 'Available',   '2023-06-11'),
  ('LIB-000015', '9780062316097', 'C-01', 'Available',   '2023-07-01'),  -- Sapiens (returned loan)
  ('LIB-000016', '9780062316097', 'C-01', 'Available',   '2023-07-01'),
  ('LIB-000017', '9780132350884', 'D-01', 'OnLoan',      '2023-08-08'),  -- Clean Code #1 (Alice, OVERDUE)
  ('LIB-000018', '9780132350884', 'D-01', 'Available',   '2023-08-08'),
  ('LIB-000019', '9780201633610', 'D-01', 'Available',   '2023-08-08'),
  ('LIB-000020', '9780321125217', 'D-01', 'Available',   '2023-08-08'),
  ('LIB-000021', '9780135957059', 'D-01', 'Available',   '2024-01-15'),
  ('LIB-000022', '9780812550702', 'A-02', 'Available',   '2024-01-15'),
  ('LIB-000023', '9780756404741', 'A-02', 'Available',   '2024-02-20'),
  ('LIB-000024', '9780765311788', 'A-02', 'Available',   '2024-02-20'),
  ('LIB-000025', '9780393317558', 'C-01', 'Available',   '2024-03-03'),
  ('LIB-000026', '9780307588371', 'B-01', 'Available',   '2024-03-03'),
  ('LIB-000027', '9780553418026', 'A-02', 'Available',   '2024-04-04'),
  ('LIB-000028', '9780553418026', 'A-02', 'Available',   '2024-04-04'),
  ('LIB-000029', '9780345335463', 'A-02', 'Available',   '2024-05-05')
) AS v(barcode, isbn, shelf_code, status, acquired_on)
JOIN books b   ON b.isbn = v.isbn AND b.deleted_at IS NULL
JOIN shelves s ON s.code = v.shelf_code
ON CONFLICT (barcode) WHERE deleted_at IS NULL DO NOTHING;

-- ---------------------------------------------------------------- loans (borrow + return transactions)
-- Dates are relative to now() so the demo always shows one ACTIVE, one OVERDUE and RETURNED loans.
INSERT INTO loans (copy_id, book_id, borrower_id, issued_by_id, returned_to_id, borrowed_at, due_at, returned_at, status)
SELECT c.id,
       c.book_id,
       borrower.id,
       issuer.id,
       receiver.id,
       now() - v.borrowed_days_ago * INTERVAL '1 day',
       now() - v.borrowed_days_ago * INTERVAL '1 day' + INTERVAL '14 days',
       CASE WHEN v.returned_days_ago IS NULL THEN NULL ELSE now() - v.returned_days_ago * INTERVAL '1 day' END,
       CASE WHEN v.returned_days_ago IS NULL THEN 'Active' ELSE 'Returned' END
FROM (VALUES
  -- barcode,     borrower,              issued by,                  borrowed, returned, returned to
  ('LIB-000001', 'alice@library.local', 'alice@library.local',        3,  NULL::int, NULL),                       -- active (self-borrow)
  ('LIB-000017', 'alice@library.local', 'librarian@library.local',   20,  NULL::int, NULL),                       -- overdue (assigned by librarian)
  ('LIB-000015', 'alice@library.local', 'alice@library.local',       45,  35,        'alice@library.local'),     -- returned (self-return)
  ('LIB-000010', 'bob@library.local',   'bob@library.local',          5,  NULL::int, NULL),                       -- active, last copy
  ('LIB-000004', 'bob@library.local',   'librarian@library.local',   30,  18,        'librarian@library.local')  -- returned at the desk
) AS v(barcode, borrower_email, issuer_email, borrowed_days_ago, returned_days_ago, returned_to_email)
JOIN book_copies c    ON c.barcode = v.barcode AND c.deleted_at IS NULL
JOIN users borrower   ON borrower.email = v.borrower_email
JOIN users issuer     ON issuer.email   = v.issuer_email
LEFT JOIN users receiver ON receiver.email = v.returned_to_email
WHERE NOT EXISTS (SELECT 1 FROM loans l WHERE l.copy_id = c.id AND l.borrower_id = borrower.id);

COMMIT;
