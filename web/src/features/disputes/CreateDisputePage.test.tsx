import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { disputeDetails, problem, transaction } from '../../test/fixtures';
import { renderRoute } from '../../test/render';
import { api, http, HttpResponse, server } from '../../test/server';
import { CreateDisputePage } from './CreateDisputePage';

const page = () =>
  renderRoute(<CreateDisputePage />, {
    path: '/transactions/:transactionId/dispute',
    url: '/transactions/tx-1/dispute',
  });

const withTransaction = (overrides: Parameters<typeof transaction>[0] = {}) =>
  server.use(http.get(api('/transactions/:id'), () => HttpResponse.json(transaction(overrides))));

describe('CreateDisputePage', () => {
  it('summarises the transaction being disputed', async () => {
    withTransaction();
    page();

    expect(await screen.findByText('R 1 249.00')).toBeInTheDocument();
    expect(screen.getByText('•••• 4821')).toBeInTheDocument();
    expect(screen.getByText('A26111400001')).toBeInTheDocument();
  });

  it('explains every missing field instead of submitting', async () => {
    withTransaction();
    const { user } = page();

    await user.click(await screen.findByRole('button', { name: 'Submit dispute' }));

    expect(await screen.findByText('Choose the reason that best describes the problem')).toBeInTheDocument();
    expect(screen.getByText(/Please give us a little more detail/)).toBeInTheDocument();
    expect(screen.getByText('Please confirm that the information is correct')).toBeInTheDocument();
  });

  it('submits the dispute and opens it', async () => {
    // Once disputed, the transaction becomes ineligible server-side and is refetched; the customer must
    // still land on the new dispute. (The timing-sensitive version of this is covered end to end.)
    let disputed = false;
    let body: unknown;
    server.use(
      http.get(api('/transactions/:id'), () =>
        HttpResponse.json(
          disputed
            ? transaction({
                canDispute: false,
                disputeBlockedReason: 'This transaction already has a dispute.',
              })
            : transaction(),
        ),
      ),
      http.post(api('/disputes'), async ({ request }) => {
        body = await request.json();
        disputed = true;
        return HttpResponse.json(disputeDetails({ status: 'Submitted' }), { status: 201 });
      }),
    );
    const { user } = page();

    await user.click(await screen.findByRole('radio', { name: /I was charged more than once/ }));
    await user.type(screen.getByLabelText('Describe the problem'), 'Charged twice for order 10293.');
    await user.click(screen.getByRole('checkbox', { name: /true and correct/ }));
    await user.click(screen.getByRole('button', { name: 'Submit dispute' }));

    expect(await screen.findByTestId('location')).toHaveTextContent('/disputes/dsp-1');
    expect(body).toEqual({
      transactionId: 'tx-1',
      reason: 'DuplicateCharge',
      description: 'Charged twice for order 10293.',
    });
  });

  it('shows the reason when the server rejects the dispute', async () => {
    withTransaction();
    server.use(
      http.post(api('/disputes'), () =>
        HttpResponse.json(
          problem(
            409,
            'This transaction already has a dispute. You can track its progress on the Disputes page.',
            'dispute.already_exists',
          ),
          { status: 409 },
        ),
      ),
    );
    const { user } = page();

    await user.click(await screen.findByRole('radio', { name: /I didn't make this transaction/ }));
    await user.type(screen.getByLabelText('Describe the problem'), 'I never shopped here before.');
    await user.click(screen.getByRole('checkbox', { name: /true and correct/ }));
    await user.click(screen.getByRole('button', { name: 'Submit dispute' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('This transaction already has a dispute.');
  });

  it('explains why a transaction cannot be disputed and links to an existing dispute', async () => {
    withTransaction({
      canDispute: false,
      disputeBlockedReason: 'This transaction already has a dispute.',
      dispute: { id: 'dsp-9', reference: 'DSP-1', status: 'Submitted' },
    });
    page();

    expect(await screen.findByText("This transaction can't be disputed")).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'View dispute' })).toHaveAttribute('href', '/disputes/dsp-9');
    expect(screen.queryByRole('button', { name: 'Submit dispute' })).not.toBeInTheDocument();
  });
});
