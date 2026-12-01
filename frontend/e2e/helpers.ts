import { expect, type Page } from '@playwright/test';

export const DEMO = {
  admin: { email: 'admin@library.local', password: 'Admin123!' },
  librarian: { email: 'librarian@library.local', password: 'Librarian123!' },
} as const;

export const unique = (prefix: string) => `${prefix}-${Date.now().toString(36)}${Math.random().toString(36).slice(2, 6)}`;

/** Random but VALID ISBN-13 (979 prefix + check digit), so every run can create a new book. */
export function newIsbn(): string {
  const digits = '979' + Array.from({ length: 9 }, () => Math.floor(Math.random() * 10)).join('');
  const sum = [...digits].reduce((acc, d, i) => acc + Number(d) * (i % 2 === 0 ? 1 : 3), 0);
  return digits + ((10 - (sum % 10)) % 10);
}

export async function signIn(page: Page, email: string, password: string) {
  await page.goto('/login');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('heading', { level: 1, name: /Hello/ })).toBeVisible();
}

export async function signOut(page: Page) {
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByRole('heading', { name: /Sign in/ })).toBeVisible();
}

export async function registerMember(page: Page) {
  const email = `${unique('member')}@e2e.test`;
  const password = 'E2ePassw0rd';
  await page.goto('/register');
  await page.getByLabel('First name').fill('Eve');
  await page.getByLabel('Last name').fill('Tester');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByLabel('Confirm password').fill(password);
  await page.getByRole('button', { name: 'Create account' }).click();
  await expect(page.getByRole('heading', { name: /Hello, Eve/ })).toBeVisible();
  return { email, password, name: 'Eve Tester' };
}

/** Picks an option in an MUI Autocomplete by typing it (robust against popup open/close timing). */
export async function pickOption(page: Page, comboboxLabel: string, option: string) {
  const input = page.getByRole('combobox', { name: comboboxLabel });
  await input.click();
  await input.fill(option);
  await page.getByRole('option', { name: option, exact: true }).click();
  // Wait until the choice is rendered as a chip (the URL update re-renders the field) before the next action.
  await expect(page.locator('.MuiAutocomplete-root', { has: input }).getByText(option, { exact: true })).toBeVisible();
}
