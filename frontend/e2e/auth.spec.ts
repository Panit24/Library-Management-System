import { expect, test } from '@playwright/test';
import { DEMO, registerMember, signIn, signOut } from './helpers';

test.describe('Authentication & role-based navigation', () => {
  test('a visitor registers as a member and only sees member navigation', async ({ page }) => {
    await registerMember(page);

    const nav = page.getByRole('navigation', { name: 'Main navigation' });
    await expect(nav.getByRole('link', { name: 'My loans' })).toBeVisible();
    await expect(nav.getByRole('link', { name: 'Circulation desk' })).toHaveCount(0);

    await page.goto('/inventory');
    await expect(page.getByText('403: Not allowed')).toBeVisible();
  });

  test('wrong credentials show a generic error', async ({ page }) => {
    await page.goto('/login');
    await page.getByLabel('Email').fill(DEMO.librarian.email);
    await page.getByLabel('Password').fill('definitely-wrong-1');
    await page.getByRole('button', { name: 'Sign in' }).click();
    await expect(page.getByText('Invalid email or password.')).toBeVisible();
  });

  test('a deep link survives sign-in, and sign-out starts the next user fresh', async ({ page }) => {
    await page.goto('/history');
    await page.getByLabel('Email').fill(DEMO.librarian.email);
    await page.getByLabel('Password').fill(DEMO.librarian.password);
    await page.getByRole('button', { name: 'Sign in' }).click();
    await expect(page.getByRole('heading', { name: 'Transaction history' })).toBeVisible();

    await signOut(page);
    await signIn(page, DEMO.admin.email, DEMO.admin.password); // lands on the dashboard, not /history
    await expect(page.getByRole('navigation', { name: 'Main navigation' }).getByRole('link', { name: 'Users' })).toBeVisible();
  });
});
