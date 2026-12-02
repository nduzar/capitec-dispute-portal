import { expect, test } from '@playwright/test';
import path from 'node:path';
import { customers, signIn } from './support';

// Regenerates the README screenshots: `SCREENSHOTS=1 npm run test:e2e -- screenshots`.
test.skip(!process.env.SCREENSHOTS, 'Set SCREENSHOTS=1 to refresh docs/screenshots');

const shot = (name: string) =>
  path.join(import.meta.dirname, '..', '..', 'docs', 'screenshots', `${name}.png`);

test('capture README screenshots', async ({ page }) => {
  await page.goto('/login');
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
  await page.screenshot({ path: shot('01-sign-in') });

  await signIn(page, customers.thandi);
  await expect(page.getByText('Recent transactions')).toBeVisible();
  await page.waitForLoadState('networkidle');
  await page.screenshot({ path: shot('02-overview'), fullPage: true });

  await page.goto('/transactions');
  await expect(page.getByRole('table')).toBeVisible();
  await page.screenshot({ path: shot('03-transactions') });

  await page.goto('/transactions?q=Takealot');
  await page
    .getByRole('link', { name: /^Dispute Takealot\.com R\s1\s249\.00/ })
    .first()
    .click();
  await page.getByRole('radio', { name: /charged more than once/ }).check();
  await page
    .getByLabel('Describe the problem')
    .fill('I was charged twice for the same order, two minutes apart.');
  await page.screenshot({ path: shot('04-raise-dispute'), fullPage: true });

  await page.goto('/disputes?view=history');
  await page.getByRole('link', { name: /PAYPAL \*DIGIMARKET/ }).click();
  await expect(page.getByRole('heading', { name: 'PAYPAL *DIGIMARKET' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Timeline' })).toBeVisible();
  await page.screenshot({ path: shot('05-dispute-detail'), fullPage: true });

  await page.goto('/disputes?view=history');
  await expect(page.getByRole('link', { name: /Mr Price Home/ })).toBeVisible();
  await page.screenshot({ path: shot('06-dispute-history') });
});
