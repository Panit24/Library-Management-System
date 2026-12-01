import { expect, test } from '@playwright/test';
import { DEMO, newIsbn, pickOption, registerMember, signIn, signOut, unique } from './helpers';

test.describe('Borrowing, returning and history (full stack)', () => {
  test('member borrows and returns a book; it appears in history', async ({ page }) => {
    await registerMember(page);

    await page.goto('/catalog?q=martian');
    await page.getByRole('link', { name: /The Martian/ }).click();
    const borrow = page.getByRole('button', { name: 'Borrow this book' });
    await borrow.click();
    await expect(page.getByText(/Borrowed! Copy/)).toBeVisible();

    // Duplicate active borrowing of the same title is refused by the API.
    await borrow.click();
    await expect(page.getByText('The user already has an active loan of this book.')).toBeVisible();

    await page.goto('/my-loans');
    const row = page.getByRole('row', { name: /The Martian.*Active/ });
    await row.getByRole('button', { name: 'Return' }).click();
    await page.getByRole('dialog').getByRole('button', { name: 'Return' }).click();
    await expect(page.getByText(/Returned "The Martian"/)).toBeVisible();

    await page.getByRole('tab', { name: 'Returned' }).click();
    await expect(page.getByRole('row', { name: /The Martian.*Returned/ })).toBeVisible();
  });

  test('librarian catalogues a book, lends its copy at the desk, processes the return, and history shows it', async ({ page }) => {
    const member = await registerMember(page);
    await signOut(page);
    await signIn(page, DEMO.librarian.email, DEMO.librarian.password);

    // 1) Catalogue a new title with one copy.
    const title = unique('E2E Book');
    const barcode = unique('E2E').toUpperCase();
    await page.goto('/inventory');
    await page.getByRole('button', { name: 'Add book' }).click();
    const dialog = page.getByRole('dialog');
    await dialog.getByLabel('ISBN').fill(newIsbn());
    await dialog.getByLabel('Title').fill(title);
    await pickOption(page, 'Authors (in order)', 'Frank Herbert'); // (Escape here would close the whole dialog)
    await dialog.getByLabel('Publisher').click();
    await page.getByRole('option', { name: 'Ace Books' }).click();
    await dialog.getByRole('button', { name: 'Add copy' }).click();
    await dialog.getByLabel('Barcode').fill(barcode);
    await dialog.getByRole('button', { name: 'Save' }).click();
    await expect(page.getByRole('heading', { level: 1, name: title })).toBeVisible();
    await expect(page.getByRole('cell', { name: barcode, exact: true })).toBeVisible();

    // 2) Lend the copy at the circulation desk by barcode.
    await page.goto('/circulation');
    await page.getByLabel('Borrower').fill(member.email);
    await page.getByRole('option', { name: new RegExp(member.email) }).click();
    await page.getByLabel('Copy barcode').fill(barcode.toLowerCase());
    await page.getByRole('button', { name: 'Lend' }).click();
    await expect(page.getByText(new RegExp(`lent to ${member.name}`))).toBeVisible();

    // 3) Assigning the same copy again is refused (it is on loan).
    await page.getByLabel('Copy barcode').fill(barcode);
    await page.getByRole('button', { name: 'Lend' }).click();
    await expect(page.getByRole('alert').filter({ hasText: /not available|already has an active loan/ })).toBeVisible();

    // 4) Process the return.
    await page.getByRole('textbox', { name: 'Find loans' }).fill(barcode);
    const loanRow = page.getByRole('row', { name: new RegExp(title) });
    await loanRow.getByRole('button', { name: 'Return' }).click();
    await expect(page.getByText(new RegExp(`Returned "${title}"`))).toBeVisible();

    // 5) Complete history shows user, book, dates and status.
    await page.goto('/history');
    await page.getByLabel('Search').fill(barcode);
    const historyRow = page.getByRole('row', { name: new RegExp(title) });
    await expect(historyRow).toContainText(member.name);
    await expect(historyRow).toContainText('Returned');
  });

  test('admin creates a librarian account who can then open the circulation desk', async ({ page }) => {
    await signIn(page, DEMO.admin.email, DEMO.admin.password);
    const email = `${unique('librarian')}@e2e.test`;
    await page.goto('/users');
    await page.getByRole('button', { name: 'New account' }).click();
    const dialog = page.getByRole('dialog');
    await dialog.getByLabel('First name').fill('Lena');
    await dialog.getByLabel('Last name').fill('Shelf');
    await dialog.getByLabel('Email').fill(email);
    await dialog.getByLabel('Initial password').fill('Librarian9');
    await dialog.getByRole('button', { name: 'Create' }).click();
    await expect(page.getByText(/Created librarian Lena Shelf/)).toBeVisible();

    await signOut(page);
    await signIn(page, email, 'Librarian9');
    await page.goto('/circulation');
    await expect(page.getByRole('heading', { name: 'Circulation desk' })).toBeVisible();
  });
});
