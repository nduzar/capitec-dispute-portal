import { expect, test } from '@playwright/test';
import { customers, PASSWORD } from './support';

test('signed-out visitors are sent to sign in and returned to where they were going', async ({ page }) => {
  await page.goto('/disputes?view=history');
  await expect(page).toHaveURL(/\/login\?returnTo=/);

  await page.getByLabel('E-mail address').fill(customers.thandi);
  await page.getByLabel('Password').fill('not-my-password');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('alert')).toContainText('The e-mail address or password is incorrect.');

  await page.getByLabel('Password').fill(PASSWORD);
  await page.getByRole('button', { name: 'Sign in' }).click();

  await expect(page).toHaveURL(/\/disputes\?view=history$/);
  await expect(page.getByRole('tab', { name: /History/ })).toHaveAttribute('aria-selected', 'true');
  // Seeded historic disputes: one of each outcome.
  await expect(page.getByRole('link', { name: /PAYPAL \*DIGIMARKET/ })).toContainText('Resolved');
  await expect(page.getByRole('link', { name: /Mr Price Home/ })).toContainText('Declined');
  await expect(page.getByRole('link', { name: /Uber/ })).toContainText('Withdrawn');
});

test('signing out ends the session', async ({ page }) => {
  await page.goto('/login');
  await page.getByRole('button', { name: /Johan van der Merwe/ }).click();
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('heading', { name: /Johan/ })).toBeVisible();

  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page).toHaveURL(/\/login$/);

  await page.goto('/transactions');
  await expect(page).toHaveURL(/\/login\?returnTo=%2Ftransactions/);
});
