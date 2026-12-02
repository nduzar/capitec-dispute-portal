import { screen, waitFor } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { notification } from '../../test/fixtures';
import { renderRoute } from '../../test/render';
import { api, http, HttpResponse, server } from '../../test/server';
import { NotificationBell } from './NotificationBell';

describe('NotificationBell', () => {
  it('shows the unread count and lists the simulated confirmations', async () => {
    server.use(
      http.get(api('/notifications'), () =>
        HttpResponse.json({
          items: [
            notification(),
            notification({
              id: 'n-2',
              title: 'Dispute DSP-1 is under review',
              isRead: true,
              deliveryStatus: 'Pending',
            }),
          ],
          unreadCount: 1,
        }),
      ),
    );
    const { user } = renderRoute(<NotificationBell />);

    const bell = await screen.findByRole('button', { name: 'Notifications, 1 unread' });
    await user.click(bell);

    const panel = screen.getByRole('region', { name: 'Notifications' });
    expect(panel).toHaveTextContent('Dispute DSP-261202-BNGPD received');
    expect(panel).toHaveTextContent('E-mail sent');
    expect(panel).toHaveTextContent('Sending e-mail…');
  });

  it('marks a notification as read and opens its dispute', async () => {
    const read: string[] = [];
    server.use(
      http.get(api('/notifications'), () => HttpResponse.json({ items: [notification()], unreadCount: 1 })),
      http.post(api('/notifications/:id/read'), ({ params }) => {
        read.push(String(params.id));
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderRoute(<NotificationBell />);

    await user.click(await screen.findByRole('button', { name: /Notifications, 1 unread/ }));
    await user.click(screen.getByRole('button', { name: /Dispute DSP-261202-BNGPD received/ }));

    expect(await screen.findByTestId('location')).toHaveTextContent('/disputes/dsp-1');
    expect(read).toEqual(['n-1']);
  });

  it('marks everything as read', async () => {
    let markedAll = false;
    server.use(
      http.get(api('/notifications'), () =>
        HttpResponse.json(
          markedAll
            ? { items: [notification({ isRead: true })], unreadCount: 0 }
            : { items: [notification()], unreadCount: 1 },
        ),
      ),
      http.post(api('/notifications/read-all'), () => {
        markedAll = true;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderRoute(<NotificationBell />);

    await user.click(await screen.findByRole('button', { name: /1 unread/ }));
    await user.click(screen.getByRole('button', { name: 'Mark all as read' }));

    await waitFor(() => expect(screen.getByRole('button', { name: 'Notifications' })).toBeInTheDocument());
    expect(markedAll).toBe(true);
  });
});
