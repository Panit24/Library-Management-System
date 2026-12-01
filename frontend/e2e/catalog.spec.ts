import { expect, test } from '@playwright/test';
import { pickOption, registerMember } from './helpers';

test.describe('Catalog search, boolean filters, sorting and pagination', () => {
  test.beforeEach(async ({ page }) => {
    await registerMember(page);
  });

  test('Science Fiction AND Fantasy finds Dragonflight, and the filter lives in the URL', async ({ page }) => {
    await page.goto('/catalog');
    await pickOption(page, 'In ALL of (AND)', 'Science Fiction');
    await pickOption(page, 'In ALL of (AND)', 'Fantasy');

    await expect(page.getByText('1 book ·')).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Dragonflight' })).toBeVisible();
    expect(new URL(page.url()).searchParams.getAll('categoriesAll')).toHaveLength(2);

    await page.reload(); // state restored from the URL
    await expect(page.getByRole('heading', { name: 'Dragonflight' })).toBeVisible();
  });

  test('Fantasy NOT Children excludes children\'s books', async ({ page }) => {
    await page.goto('/catalog');
    await pickOption(page, 'In ANY of (OR)', 'Fantasy');
    await pickOption(page, 'EXCLUDE (NOT)', 'Children');

    await expect(page.getByRole('heading', { name: 'Good Omens' })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'The Hobbit' })).toHaveCount(0);
  });

  test('free-text search, author sort and pagination', async ({ page }) => {
    await page.goto('/catalog');
    await page.getByRole('textbox', { name: 'Search the catalog' }).fill('tolkien');
    await expect(page.getByRole('heading', { name: 'The Hobbit' })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Dune' })).toHaveCount(0);

    await page.goto('/catalog?sort=author_last_asc');
    // Primary authors A–Z in the demo data start with Adams, Asimov, Card…
    await expect(page.locator('h2').first()).toHaveText("The Hitchhiker's Guide to the Galaxy");
    await page.getByRole('button', { name: 'Go to page 2' }).click();
    await expect(page).toHaveURL(/page=2/);
  });
});
