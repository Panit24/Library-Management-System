Requirements of the Library Management System

I am developing the app on macOS

I want to learn how to design and develop a Library Management System that is scalable, maintainable, and well-architected enterprise applications.

Functional Requirements

1. Authentication & Authorization
   Implement a secure authentication mechanism like JWT and Bcrypt with role-based access control.
   The system must support at least the following user roles:
   Librarian / Administrator can
   Manage library inventory
   Add, update, and delete books
   Assign books to users
   Process book returns
   View borrowing and return history
   // —————————————————-
   End User can
   Search available books
   View book details
   Borrow books
   Return borrowed books
   View personal borrowing history

2. Book Inventory Management
   The system should allow librarians to manage book inventory.
   Each book should include, at minimum, the following information:
   ISBN
   Title
   Author
   Publisher
   Publication Year
   Category / Genre
   Shelf / Location
   Availability Status
   // —————————————————-
   The system must support:
   Creating new book records
   Updating book information
   Removing books from inventory
   Tracking book availability
   Assigning books to physical locations or shelves

3. Search & Filtering
   Users should be able to search and filter books using various criteria, including:
   Title
   Author
   ISBN
   Category
   Availability Status

I want pagination, and Multi-select & Boolean Logic Advanced Filtering Capability: Select multiple categories or availability statuses at once (e.g., Available OR On Loan, or Sci-Fi AND Fantasy), or exclude specific tags/categories. And Alphabetical Sorting Option: Title (A–Z / Z–A) or Author Last/Full Name (A–Z / Z–A).

4. Borrowing & Return Process
   Borrowing
   The system should:
   Allow books to be assigned to users
   Prevent borrowing when a book is unavailable
   Record the borrowing date
   Track the current borrower
   // —————————————————-
   Returning
   The system should:
   Process book returns
   Update inventory availability
   Record the return date
   Maintain historical borrowing records

5. Transaction History
   Maintain a complete history of all borrowing and return transactions, including:
   User information
   Book information
   Borrow date
   Return date
   Transaction status

Technical Requirements
Architecture
The solution should follow a Three-Tier Architecture, clearly separating:
Presentation Layer
User Interface
Business Layer
Business Logic and Application Services
Data Access Layer
Database Operations and Data Persistence

The implementation should demonstrate:
Separation of concerns
SOLID principles
Dependency Injection
Proper exception handling
Logging strategy
Clean and maintainable code structure

Also do Unit + Integration Tests paired with Docker Support so that my friend can test (on either macOS or Window OS) that the system actually works end-to-end.

Backend
Preferred Technology
• .NET 8 / ASP.NET Core Web API
Expected practices:
RESTful API design
Input validation
Authentication and authorization
Error handling
Object mapping
Repository and/or CQRS patterns (optional)

Frontend
Preferred Technology
• React Typescript

The user interface should demonstrate:
Responsive design
Intuitive navigation
Form validation
Error handling
State management approach

Database
Preferred Database
• Postgresql through pgAdmin4

Please provide for me:
Database schema
Entity Relationship Diagram (ERD)
Database creation script

Documentation
A README file containing:
Setup and installation instructions
Solution architecture overview
Technology stack and rationale
Assumptions and design decisions

Architecture Diagram
Provide a high-level architecture diagram illustrating:
Major system components
Application layers
Data flow
Key architectural decisions
