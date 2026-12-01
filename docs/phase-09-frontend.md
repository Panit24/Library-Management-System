# Phase 9: React Frontend

**Status:** complete

## 1. Objective
A responsive, role-aware React + TypeScript single-page app that covers every user journey:
- **Members:** sign in or register, search, filter and sort the catalog, view details, borrow, return, see personal history.
- **Librarians/admins:** dashboard, inventory, reference data, circulation desk (assign and return), complete transaction history.
- **Admins:** user management.

It talks to the ASP.NET Core API over HTTP and **does not duplicate business logic**.

## 2. Toolchain & libraries
Node **22 LTS** was installed user-locally to `~/.local/node22`; the checksum was verified, no `sudo` was needed, and the system Node 16 was left untouched. It is pinned in `frontend/.nvmrc`. All package versions are pinned exactly, and none is newer than two weeks.

| Library | Why it was introduced |
|---|---|
| Vite 7 | Fast dev server and HMR; production build; a dev **proxy** so the browser calls `/api` on the same origin (no CORS) |
| MUI 7 (+ Emotion) | Accessible components; responsive grid, drawer and breakpoints; tables, autocomplete, dialogs |
| React Router 7 | Nested layout, role-guarded routes, `lazy` route code-splitting |
| TanStack Query 5 | **Server-state** management: caching, loading/error flags, `keepPreviousData` pagination, invalidation after mutations, retry policy |
| Axios | One HTTP client with interceptors (Bearer token, global 401 handling, ProblemDetails → `ApiError`) |
| React Hook Form + Zod 4 | Performant forms with typed schema validation; server field errors mapped back onto inputs |
| Vitest + Testing Library + user-event | Component and unit tests in a jsdom browser simulation |
| ESLint 9 + typescript-eslint | Static analysis (incl. React hooks rules). *Note: npm reports ESLint 9 as end-of-life now that 10 is out; it's dev-only, and upgrading is a follow-up* |

## 3. Structure
```
frontend/src
├─ api/          types.ts (DTO mirrors) · httpClient.ts (Axios + interceptors) · apiError.ts · endpoints.ts · queryKeys.ts
├─ auth/         AuthContext (session state) · authStorage · RequireAuth (route guard)
├─ app/          App (providers) · router (routes, lazy staff pages) · theme
├─ components/   AppLayout (role-based nav) · QueryState · LoanTable · StatusChip · UserPicker · DebouncedTextField
│                ConfirmDialog · Notifications (toasts) · ErrorBoundary · PageHeader · Forbidden/NotFound
├─ features/
│  ├─ auth/        LoginPage · RegisterPage · schemas (Zod)
│  ├─ dashboard/   DashboardPage (member and staff variants)
│  ├─ catalog/     CatalogPage · FilterPanel · BookCard · catalogParams (URL ⇄ query) · BookDetailsPage · CopyDialogs
│  ├─ loans/       MyLoansPage
│  ├─ inventory/   InventoryPage · BookFormDialog · ReferenceDataPage · lookupHooks
│  ├─ circulation/ CirculationDeskPage · TransactionHistoryPage
│  └─ users/       UsersPage (admin)
└─ test/         setup · renderWithProviders
```
The code is organized **by feature** (vertical slices) instead of by type ("all components", "all hooks"), mirroring the backend modules. Shared pieces live in `components/`, `api/` and `auth/`.

## 4. Pages
| Route | Who | What |
|---|---|---|
| `/login`, `/register` | Anyone | Validated forms; generic login errors; the session survives a page refresh |
| `/` | All | Dashboard: member counters and current loans, or staff statistics, most overdue and recent transactions |
| `/catalog` | All | Search, **AND / OR / NOT category filters**, multi-status filter, 6 sort orders, pagination; everything lives in the URL |
| `/catalog/:id` | All | Details and copies with shelf. Members: **Borrow**. Staff: edit, delete, add, move or retire copies, **lend a copy to a user** |
| `/my-loans` | Members | Personal history (All / Active / Overdue / Returned) with **Return** |
| `/circulation` | Staff | Assign by user search + barcode; process returns (overdue first) |
| `/history` | Staff | Complete transaction history with status, text and date filters |
| `/inventory`, `/reference-data` | Staff | Book table + add dialog; CRUD for authors, publishers, categories, shelves |
| `/users` | Admin | Search, create staff accounts, change roles, activate/deactivate |

## 5. Design decisions

### 5.1 State management: right tool per kind of state
| State | Where it lives | Why |
|---|---|---|
| **Server data** (books, loans, users…) | TanStack Query cache | It is *borrowed* from the server. Query keys are hierarchical, so one mutation can invalidate `['books']`, `['loans']` and `['dashboard']` together |
| **Session** (user, token) | React Context + `sessionStorage` | The only truly global client state |
| **Search/filter/sort/page** | **The URL** | Shareable, bookmarkable, and Back/Forward restore previous searches |
| **Form state** | React Hook Form | Field-level re-renders, validation |
| Purely local UI (dialog open…) | `useState` | Local |

Redux was not needed: once server state is handled by a cache, very little global client state remains.

### 5.2 No duplicated business logic
The frontend never decides availability, permissions or rules. It **displays** what the API computed (`availableCopies`, `status: Overdue`) and **asks** the API to act. The Borrow button is disabled when `availableCopies === 0` as a hint only; the API still enforces BR-1 to BR-4. Route guards and role-based navigation are **UX**, not security: every rule is enforced again by the API (Phase 4).

### 5.3 Errors, loading and empty states
- **`ApiError`** normalizes every failure (network, 4xx, 5xx, 429) from ProblemDetails, so components only ever deal with one shape.
- **`QueryState`** renders loading, error-with-Retry, empty-with-hint or content consistently.
- **Mutations** use `useLibraryMutation`: a success toast, cache invalidation, and the API's message on error (e.g. *"The user already has an active loan of this book."*).
- **Forms:** Zod gives instant feedback, and `applyServerErrors` puts 400 field errors from the API next to the right input.
- **401 handling:** the Axios interceptor ends the session and the login page explains *"Your session has ended"*. A timer also signs out exactly when the token expires.
- **`ErrorBoundary`** catches rendering bugs, so the user never sees a blank page.
- **Retry policy:** only network/5xx errors are retried (once); retrying a 400/403/404 can never succeed.

### 5.4 Performance & UX details
- **Debounced inputs**, so typing in the search box doesn't send a request per keystroke.
- **`keepPreviousData`**: the previous page stays visible while the next one loads (thin progress bar, no flicker).
- **Code-splitting:** staff screens are separate chunks (2–9 KB each) downloaded only by staff.
- **Responsive:** permanent drawer on desktop, hamburger menu on mobile; filters move into a slide-out drawer; secondary table columns hide on small screens.
- **Accessibility:** semantic headings, labelled inputs and buttons, `aria-label`s on icon buttons; MUI components are ARIA-compliant.

### 5.5 A real bug found by browser testing
After a member clicked **Sign out** on a page, the route guard redirected to `/login` *remembering that page*, so the **next** user to sign in on that browser landed on the previous user's page. Navigating before clearing the session didn't help, because router navigation is applied asynchronously. **Fix:** the auth state records a deliberate sign-out (`signedOut`), and the guard only remembers "where you were" for *unplanned* redirects (deep link, expired session). A regression test covers it.

### 5.6 Testing note (Vitest quirk)
With a `beforeEach(() => mock.mockReset()/mockClear())` hook, a rejected mocked API call was reported as a test failure even though the component caught it. Enabling Vitest's built-in **`clearMocks: true`** config gives the same isolation without the hook, and the tests now pass deterministically. *Lesson: prefer framework-level test isolation over hand-written hooks.*

## 6. Verification
| Check | Result |
|---|---|
| `tsc` (strict, `noUncheckedIndexedAccess`) | ✅ |
| ESLint | ✅ |
| Vitest: 21 tests (URL params round-trip and sanitizing; `ApiError` mapping; FilterPanel OR/AND/NOT + exclusion of already-required categories; QueryState; login validation, server error and success; route guard redirect, 403, allow, sign-out without "from") | ✅ |
| `vite build` | ✅ (staff chunks split) |
| **Real browser walkthrough** (Playwright + Chromium against `dotnet run` + `vite`), 15 steps with screenshots: login redirect-back, member dashboard, AND filter (URL updated), author sort, borrow, my loans, return, member 403 on staff page, staff dashboard, circulation desk, assign by lowercase barcode, history, add-book validation, reference data, mobile catalog and navigation | ✅ no console errors |

## 7. Running it
```bash
# terminal 1: API (http://localhost:5080)
cd backend && dotnet run --project src/Library.Api
# terminal 2: frontend (http://localhost:5173)
export PATH=~/.local/node22/bin:$PATH   # or: nvm use (reads .nvmrc)
cd frontend && npm install && npm run dev
npm test          # unit/component tests
npm run build     # production bundle in dist/
```
`VITE_API_PROXY_TARGET` overrides the API address used by the dev proxy (default `http://localhost:5080`).

## 8. What you learned
- Server state vs client state, and why TanStack Query removes most "global state" needs.
- Keeping UI state in the URL.
- Centralized HTTP error handling with interceptors and a single error type.
- Typed forms with schema validation, plus surfacing server-side validation.
- Route guards are UX, not security.
- Code-splitting, debouncing, responsive layout with breakpoints.
- Testing React with Testing Library: test behaviour the way a user experiences it.

## 9. How this connects
- **Phases 4–8:** every screen maps to endpoints built earlier (`/auth`, `/books`, `/loans`, `/dashboard`, `/users`). ProblemDetails from Phase 3 power the error UX.
- **Phase 6:** the filter panel is a 1:1 UI for the API's boolean filter parameters.
- **To Phase 11:** the production build is served by nginx in Docker, and the Playwright walkthrough becomes the formal E2E suite.
