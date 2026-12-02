import { expect, type Page } from '@playwright/test';

export const PASSWORD = 'Passw0rd!';

export const customers = {
  thandi: 'thandi.mokoena@example.com',
  johan: 'johan.vandermerwe@example.com',
  ayesha: 'ayesha.patel@example.com',
} as const;

export async function signIn(page: Page, email: string) {
  await page.goto('/login');
  await page.getByLabel('E-mail address').fill(email);
  await page.getByLabel('Password').fill(PASSWORD);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('navigation', { name: 'Main', exact: true })).toBeVisible();
}

export async function raiseDispute(
  page: Page,
  options: { search: string; merchant: RegExp; reason: RegExp; description: string },
) {
  await page.goto(`/transactions?q=${encodeURIComponent(options.search)}`);
  await page.getByRole('link', { name: options.merchant }).first().click();
  await expect(page.getByRole('heading', { name: 'Dispute a transaction' })).toBeVisible();

  await page.getByRole('radio', { name: options.reason }).check();
  await page.getByLabel('Describe the problem').fill(options.description);
  await page.getByRole('checkbox', { name: /true and correct/ }).check();
  await page.getByRole('button', { name: 'Submit dispute' }).click();

  await expect(page.getByText('Your dispute has been submitted')).toBeVisible();
  const reference =
    (await page.getByRole('status').filter({ hasText: 'submitted' }).locator('strong').textContent()) ?? '';
  expect(reference).toMatch(/^DSP-\d{6}-[A-Z0-9]{5}$/);
  return reference;
}
