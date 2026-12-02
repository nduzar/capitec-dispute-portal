import { screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { paged, transaction } from '../../test/fixtures';
import { renderRoute } from '../../test/render';
import { api, http, HttpResponse, server } from '../../test/server';
import { TransactionsPage } from './TransactionsPage';

const transactions = [
  transaction(),
  transaction({
    id: 'tx-2',
    merchantName: 'Netflix',
    amount: 199,
    canDispute: false,
    disputeBlockedReason: 'This transaction already has a dispute.',
    dispute: { id: 'dsp-9', reference: 'DSP-261120-AAAAA', status: 'UnderReview' },
  }),
  transaction({
    id: 'tx-3',
    merchantName: 'Builders Warehouse',
    amount: 2340.5,
    canDispute: false,
    disputeBlockedReason: 'Transactions can only be disputed within 120 days of the transaction date.',
  }),
  transaction({
    id: 'tx-4',
    merchantName: 'Ubuntu Digital (Pty) Ltd',
    description: 'Salary',
    category: 'Income',
    direction: 'Credit',
    amount: 32500,
    canDispute: false,
    disputeBlockedReason: 'Only money-out (debit) transactions can be disputed.',
  }),
];

function captureTransactionRequests() {
  const urls: URL[] = [];
  server.use(
    http.get(api('/transactions'), ({ request }) => {
      urls.push(new URL(request.url));
      return HttpResponse.json(paged(transactions, 1, 20, 45));
    }),
  );
  return urls;
}

describe('TransactionsPage', () => {
  it('lists transactions with amounts and what can be done with each', async () => {
    captureTransactionRequests();
    renderRoute(<TransactionsPage />, { path: '/transactions' });

    const table = await screen.findByRole('table');
    const rows = within(table).getAllByRole('row');
    expect(rows).toHaveLength(transactions.length + 1);

    expect(
      within(table).getByRole('link', { name: /Dispute Takealot\.com R\s1\s249\.00 on 14 Nov 2026/ }),
    ).toHaveAttribute('href', '/transactions/tx-1/dispute');
    expect(within(table).getByRole('link', { name: 'View dispute DSP-261120-AAAAA' })).toHaveAttribute(
      'href',
      '/disputes/dsp-9',
    );
    expect(within(table).getByText('Under review')).toBeInTheDocument();
    expect(within(table).getByText(/Not disputable/)).toHaveAttribute(
      'title',
      'Transactions can only be disputed within 120 days of the transaction date.',
    );
    expect(within(table).getByText('+R 32 500.00')).toBeInTheDocument();
    expect(screen.getByRole('navigation', { name: 'Pagination' })).toHaveTextContent(
      'Showing 1–20 of 45 transactions',
    );
  });

  it('searches as the customer types and keeps the filter in the URL', async () => {
    const requests = captureTransactionRequests();
    const { user, router } = renderRoute(<TransactionsPage />, { path: '/transactions' });

    await user.type(await screen.findByRole('searchbox', { name: 'Search transactions' }), 'takealot');

    await waitFor(() => expect(requests.at(-1)?.searchParams.get('search')).toBe('takealot'));
    expect(router.state.location.search).toBe('?q=takealot');
  });

  it('filters to disputed transactions and money out', async () => {
    const requests = captureTransactionRequests();
    const { user } = renderRoute(<TransactionsPage />, { path: '/transactions' });

    await user.click(await screen.findByRole('checkbox', { name: 'Only show disputed transactions' }));
    await user.selectOptions(screen.getByRole('combobox', { name: 'Money in or out' }), 'Debit');

    await waitFor(() => {
      const last = requests.at(-1);
      expect(last?.searchParams.get('disputed')).toBe('true');
      expect(last?.searchParams.get('direction')).toBe('Debit');
    });
  });

  it('restores filters from the URL and moves between pages', async () => {
    const requests = captureTransactionRequests();
    const { user } = renderRoute(<TransactionsPage />, {
      path: '/transactions',
      url: '/transactions?q=net&direction=Debit',
    });

    await screen.findByRole('table');
    expect(screen.getByRole('searchbox', { name: 'Search transactions' })).toHaveValue('net');
    expect(requests[0]?.searchParams.get('search')).toBe('net');

    await user.click(screen.getByRole('button', { name: /Next/ }));

    await waitFor(() => expect(requests.at(-1)?.searchParams.get('page')).toBe('2'));
  });

  it('shows a helpful empty state', async () => {
    server.use(http.get(api('/transactions'), () => HttpResponse.json(paged([]))));
    renderRoute(<TransactionsPage />, { path: '/transactions', url: '/transactions?q=zzz' });

    expect(await screen.findByText('No transactions found')).toBeInTheDocument();
    expect(screen.getByText('Try a different search or clear your filters.')).toBeInTheDocument();
  });
});
