import { Bell, CheckCheck, MailCheck, MailWarning, MailQuestion } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router';
import { Spinner } from '../../components/ui/Feedback';
import {
  useMarkAllNotificationsRead,
  useMarkNotificationRead,
  useNotifications,
} from '../../lib/api/queries';
import type { AppNotification } from '../../lib/api/types';
import { cn } from '../../lib/cn';
import { formatRelative } from '../../lib/format';

/** Header bell showing the simulated confirmations (also "e-mailed" by the back-end outbox). */
export function NotificationBell() {
  const [open, setOpen] = useState(false);
  const containerRef = useRef<HTMLDivElement>(null);
  const navigate = useNavigate();
  const feed = useNotifications();
  const markRead = useMarkNotificationRead();
  const markAllRead = useMarkAllNotificationsRead();

  const unread = feed.data?.unreadCount ?? 0;

  useEffect(() => {
    if (!open) return;
    const onPointerDown = (event: MouseEvent) => {
      if (!containerRef.current?.contains(event.target as Node)) setOpen(false);
    };
    const onKeyDown = (event: KeyboardEvent) => event.key === 'Escape' && setOpen(false);
    document.addEventListener('mousedown', onPointerDown);
    document.addEventListener('keydown', onKeyDown);
    return () => {
      document.removeEventListener('mousedown', onPointerDown);
      document.removeEventListener('keydown', onKeyDown);
    };
  }, [open]);

  const openNotification = (notification: AppNotification) => {
    if (!notification.isRead) markRead.mutate(notification.id);
    setOpen(false);
    if (notification.disputeId) navigate(`/disputes/${notification.disputeId}`);
  };

  return (
    <div ref={containerRef} className="relative">
      <button
        type="button"
        onClick={() => setOpen((value) => !value)}
        aria-expanded={open}
        aria-haspopup="true"
        className="relative rounded-full p-2 text-slate-600 hover:bg-slate-100 hover:text-slate-900"
      >
        <Bell aria-hidden className="size-5" />
        <span className="sr-only">{unread > 0 ? `Notifications, ${unread} unread` : 'Notifications'}</span>
        {unread > 0 && (
          <span
            aria-hidden
            data-testid="unread-count"
            className="absolute -right-0.5 -top-0.5 grid min-w-5 place-items-center rounded-full bg-rose-600 px-1 text-[11px] font-semibold leading-5 text-white ring-2 ring-white"
          >
            {unread > 9 ? '9+' : unread}
          </span>
        )}
      </button>

      {open && (
        <div
          role="region"
          aria-label="Notifications"
          className="absolute right-0 z-40 mt-2 w-[min(24rem,calc(100vw-2rem))] overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-xl"
        >
          <div className="flex items-center justify-between border-b border-slate-100 px-4 py-3">
            <p className="font-semibold text-slate-900">Notifications</p>
            <button
              type="button"
              onClick={() => markAllRead.mutate()}
              disabled={unread === 0 || markAllRead.isPending}
              className="inline-flex items-center gap-1 rounded-md px-2 py-1 text-xs font-medium text-brand-700 hover:bg-brand-50 disabled:text-slate-400 disabled:hover:bg-transparent"
            >
              <CheckCheck aria-hidden className="size-4" /> Mark all as read
            </button>
          </div>

          <div className="max-h-[26rem] overflow-y-auto">
            {feed.isPending ? (
              <div className="flex justify-center p-6 text-brand-600">
                <Spinner />
              </div>
            ) : !feed.data?.items.length ? (
              <p className="px-4 py-8 text-center text-sm text-slate-500">
                You're all caught up. Dispute confirmations and updates will appear here.
              </p>
            ) : (
              <ul className="divide-y divide-slate-100">
                {feed.data.items.map((notification) => (
                  <li key={notification.id}>
                    <button
                      type="button"
                      onClick={() => openNotification(notification)}
                      className={cn(
                        'flex w-full gap-3 px-4 py-3 text-left hover:bg-slate-50',
                        !notification.isRead && 'bg-brand-50/40',
                      )}
                    >
                      <span
                        aria-hidden
                        className={cn(
                          'mt-1.5 size-2 shrink-0 rounded-full',
                          notification.isRead ? 'bg-transparent' : 'bg-brand-600',
                        )}
                      />
                      <span className="min-w-0 flex-1">
                        <span className="block text-sm font-medium text-slate-900">
                          {notification.title}
                          {!notification.isRead && <span className="sr-only"> (unread)</span>}
                        </span>
                        <span className="mt-0.5 line-clamp-2 block text-sm text-slate-600">
                          {notification.message}
                        </span>
                        <span className="mt-1.5 flex items-center gap-3 text-xs text-slate-500">
                          <time dateTime={notification.createdAt}>
                            {formatRelative(notification.createdAt)}
                          </time>
                          <DeliveryStatus status={notification.deliveryStatus} />
                        </span>
                      </span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </div>
      )}
    </div>
  );
}

function DeliveryStatus({ status }: { status: AppNotification['deliveryStatus'] }) {
  if (status === 'Sent') {
    return (
      <span className="inline-flex items-center gap-1 text-emerald-700">
        <MailCheck aria-hidden className="size-3.5" /> E-mail sent
      </span>
    );
  }
  if (status === 'Failed') {
    return (
      <span className="inline-flex items-center gap-1 text-rose-700">
        <MailWarning aria-hidden className="size-3.5" /> E-mail failed
      </span>
    );
  }
  return (
    <span className="inline-flex items-center gap-1">
      <MailQuestion aria-hidden className="size-3.5" /> Sending e-mail…
    </span>
  );
}
