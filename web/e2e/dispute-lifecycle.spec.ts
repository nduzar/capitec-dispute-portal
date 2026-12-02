import { expect, test } from '@playwright/test';
import { customers, raiseDispute, signIn } from './support';

test('a customer disputes an unrecognised payment, is notified, and sees it resolved with a refund', async ({
  page,
}) => {
  await signIn(page, customers.ayesha);

  const reference = await raiseDispute(page, {
    search: 'PAYPAL',
    merchant: /^Dispute PAYPAL \*GLOBALTECHLTD/,
    reason: /I didn't make this transaction/,
    description: "I've never heard of this merchant and my card has been with me the whole time.",
  });

  // The page polls while the dispute is open: the back-office moves it through review to a decision.
  await expect(page.getByText(/Resolved in your favour — R\s2\s899\.00 refunded/)).toBeVisible({
    timeout: 30_000,
  });
  await expect(page.getByText('A disputes analyst is reviewing your claim.')).toBeVisible();

  // Simulated confirmations arrive in the notification centre (and are "e-mailed" by the outbox relay).
  await page.reload();
  await page.getByRole('button', { name: /Notifications, \d+ unread/ }).click();
  const notifications = page.getByRole('region', { name: 'Notifications', exact: true });
  await expect(notifications).toContainText(`Dispute ${reference} received`);
  await expect(notifications).toContainText(`Dispute ${reference} resolved in your favour`);
  await expect(notifications.getByText('E-mail sent').first()).toBeVisible();

  // The refund is a new credit on the ledger, and the original transaction now links to its dispute.
  await page.goto('/transactions?q=Dispute%20refund');
  await expect(page.getByRole('table')).toContainText(`Refund for dispute ${reference}`);
  await page.goto('/transactions?q=PAYPAL');
  await expect(page.getByRole('link', { name: `View dispute ${reference}` })).toContainText('Resolved');
});

test('a customer withdraws a dispute and it moves to their dispute history', async ({ page }) => {
  await signIn(page, customers.johan);

  const reference = await raiseDispute(page, {
    search: 'Hi-Fi',
    merchant: /^Dispute Hi-Fi Corporation/,
    reason: /I didn't receive what I paid for/,
    description: 'The television I ordered was never delivered.',
  });

  await page.getByRole('button', { name: 'Withdraw dispute' }).click();
  const dialog = page.getByRole('dialog', { name: 'Withdraw this dispute?' });
  await dialog.getByLabel('Reason (optional)').fill('The store delivered it this morning.');
  await dialog.getByRole('button', { name: 'Withdraw dispute' }).click();

  await expect(page.getByText('You withdrew this dispute')).toBeVisible();
  await expect(
    page.getByText('Dispute withdrawn by customer: The store delivered it this morning.'),
  ).toBeVisible();

  await page.getByRole('link', { name: 'All disputes' }).click();
  await page.getByRole('tab', { name: /History/ }).click();
  await expect(page.getByRole('link', { name: new RegExp(`Hi-Fi Corporation.*${reference}`) })).toContainText(
    'Withdrawn',
  );
});

test('transactions that cannot be disputed explain why', async ({ page }) => {
  await signIn(page, customers.thandi);

  await page.goto('/transactions?q=Builders%20Warehouse');
  await expect(page.getByText('Not disputable')).toHaveAttribute(
    'title',
    'Transactions can only be disputed within 120 days of the transaction date.',
  );

  await page.goto('/transactions?direction=Credit');
  await expect(page.getByRole('table')).toContainText('Salary');
  await expect(page.getByRole('table').getByRole('link', { name: /^Dispute / })).toHaveCount(0);
});
