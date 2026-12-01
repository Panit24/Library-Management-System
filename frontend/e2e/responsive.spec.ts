import { expect, test } from '@playwright/test';
import { registerMember } from './helpers';

test('mobile layout: hamburger navigation and filters drawer', async ({ page }) => {
  await registerMember(page);
  await page.goto('/catalog');

  await page.getByRole('button', { name: /Filters/ }).click();
  const available = page.getByRole('checkbox', { name: 'Available' });
  await available.click(); // state flows through the URL, so assert it rather than use check()
  await expect(available).toBeChecked();
  await page.getByRole('button', { name: 'Show results' }).click();
  await expect(page).toHaveURL(/statuses=Available/);

  await page.getByRole('button', { name: 'Open navigation' }).click();
  await page.getByRole('link', { name: 'My loans' }).click();
  await expect(page.getByRole('heading', { name: 'My loans' })).toBeVisible();
});
