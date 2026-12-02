import { screen, waitFor, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { disputeDetails, disputeListItem, paged, problem } from '../../test/fixtures';
import { renderRoute } from '../../test/render';
import { api, http, HttpResponse, server } from '../../test/server';
import { DisputeDetailPage } from './DisputeDetailPage';
import { DisputesPage } from './DisputesPage';

const detailPage = () =>
  renderRoute(<DisputeDetailPage />, { path: '/disputes/:disputeId', url: '/disputes/dsp-1' });

describe('DisputeDetailPage', () => {
  it('shows the claim, the transaction and a timeline of every status change', async () => {
    server.use(http.get(api('/disputes/:id'), () => HttpResponse.json(disputeDetails())));
    detailPage();

    expect(await screen.findByRole('heading', { name: 'Takealot.com' })).toBeInTheDocument();
    expect(screen.getByText('DSP-261202-BNGPD')).toBeInTheDocument();
    expect(screen.getByText('Updates automatically')).toBeInTheDocument();

    expect(screen.getByText('A disputes analyst is reviewing your claim.')).toBeInTheDocument();
    expect(screen.getByText('I was charged twice for the same order.')).toBeInTheDocument();
    expect(screen.getByRole('list', { name: 'Dispute progress' })).toBeInTheDocument();
  });

  it('lets the customer withdraw an open dispute', async () => {
    let current = disputeDetails();
    let withdrawBody: unknown;
    server.use(
      http.get(api('/disputes/:id'), () => HttpResponse.json(current)),
      http.post(api('/disputes/:id/withdraw'), async ({ request }) => {
        withdrawBody = await request.json();
        current = disputeDetails({
          status: 'Withdrawn',
          canWithdraw: false,
          closedAt: '2026-12-02T12:00:00Z',
          history: [
            ...current.history,
            {
              id: 'h3',
              fromStatus: 'UnderReview',
              toStatus: 'Withdrawn',
              actor: 'Customer',
              note: 'Dispute withdrawn by customer: Refunded by merchant.',
              occurredAt: '2026-12-02T12:00:00Z',
            },
          ],
        });
        return HttpResponse.json(current);
      }),
    );
    const { user } = detailPage();

    await user.click(await screen.findByRole('button', { name: 'Withdraw dispute' }));
    const dialog = await screen.findByRole('dialog', { name: 'Withdraw this dispute?' });
    await user.type(within(dialog).getByLabelText('Reason (optional)'), 'Refunded by merchant.');
    await user.click(within(dialog).getByRole('button', { name: 'Withdraw dispute' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(withdrawBody).toEqual({ reason: 'Refunded by merchant.' });
    expect(await screen.findByText('You withdrew this dispute')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Withdraw dispute' })).not.toBeInTheDocument();
  });

  it('closes the withdraw dialog with Escape without withdrawing', async () => {
    server.use(http.get(api('/disputes/:id'), () => HttpResponse.json(disputeDetails())));
    const { user } = detailPage();

    await user.click(await screen.findByRole('button', { name: 'Withdraw dispute' }));
    expect(await screen.findByRole('dialog')).toBeInTheDocument();
    await user.keyboard('{Escape}');

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('shows the outcome of a resolved dispute', async () => {
    server.use(
      http.get(api('/disputes/:id'), () =>
        HttpResponse.json(
          disputeDetails({
            status: 'Resolved',
            canWithdraw: false,
            closedAt: '2026-12-02T12:00:00Z',
            resolutionNote: 'We confirmed you were charged twice.',
            refundTransactionId: 'tx-refund',
          }),
        ),
      ),
    );
    detailPage();

    expect(await screen.findByText(/Resolved in your favour — R 1 249\.00 refunded/)).toBeInTheDocument();
    expect(screen.getByText(/We confirmed you were charged twice\./)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Withdraw dispute' })).not.toBeInTheDocument();
  });

  it('handles a dispute that does not exist', async () => {
    server.use(
      http.get(api('/disputes/:id'), () =>
        HttpResponse.json(problem(404, 'Dispute not found.'), { status: 404 }),
      ),
    );
    detailPage();

    expect(await screen.findByText('Dispute not found')).toBeInTheDocument();
  });
});

describe('DisputesPage', () => {
  it('starts on open disputes and can switch to the history view', async () => {
    const requested: (string | null)[] = [];
    server.use(
      http.get(api('/disputes'), ({ request }) => {
        const status = new URL(request.url).searchParams.get('status');
        requested.push(status);
        return HttpResponse.json(
          paged(
            status === 'Closed'
              ? [
                  disputeListItem(),
                  disputeListItem({
                    id: 'dsp-2',
                    reference: 'DSP-2',
                    status: 'Rejected',
                    merchantName: 'Mr Price Home',
                  }),
                ]
              : [],
          ),
        );
      }),
    );
    const { user, router } = renderRoute(<DisputesPage />, { path: '/disputes' });

    expect(await screen.findByText('No open disputes')).toBeInTheDocument();
    expect(screen.getByRole('tab', { name: /Open/ })).toHaveAttribute('aria-selected', 'true');

    await user.click(screen.getByRole('tab', { name: /History/ }));

    expect(await screen.findByText('Mr Price Home')).toBeInTheDocument();
    expect(screen.getByText('Declined')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Takealot\.com/ })).toHaveAttribute('href', '/disputes/dsp-1');
    expect(router.state.location.search).toBe('?view=history');
    expect(requested).toEqual(['Open', 'Closed']);
  });

  it('shows dispute totals from the summary', async () => {
    renderRoute(<DisputesPage />, { path: '/disputes' });

    expect(await screen.findByText('R 3 450.00')).toBeInTheDocument();
    expect(screen.getByRole('tab', { name: /History/ })).toHaveTextContent('3');
  });
});
