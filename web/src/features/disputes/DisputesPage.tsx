import { ChevronRight, FileSearch, History, Inbox, ShieldCheck, Wallet } from 'lucide-react';
import { Link, useSearchParams } from 'react-router';
import { LinkButton } from '../../components/ui/Button';
import { Card, PageHeader, StatTile } from '../../components/ui/Card';
import { EmptyState, ErrorState, Skeleton } from '../../components/ui/Feedback';
import { Pagination } from '../../components/ui/Pagination';
import { useDisputeSummary, useDisputes } from '../../lib/api/queries';
import type { DisputeListItem, DisputeStatusFilter } from '../../lib/api/types';
import { cn } from '../../lib/cn';
import { formatDate, formatMoney, formatRelative } from '../../lib/format';
import { DisputeStatusBadge } from './DisputeStatusBadge';

const PAGE_SIZE = 10;

const views = [
  { id: 'open', label: 'Open', status: 'Open' },
  { id: 'history', label: 'History', status: 'Closed' },
  { id: 'all', label: 'All', status: 'All' },
] as const satisfies readonly { id: string; label: string; status: DisputeStatusFilter }[];

type ViewId = (typeof views)[number]['id'];

export function DisputesPage() {
  const [params, setParams] = useSearchParams();
  const view = views.find((v) => v.id === params.get('view')) ?? views[0];
  const page = Math.max(1, Number(params.get('page')) || 1);

  const summary = useDisputeSummary();
  const disputes = useDisputes({ status: view.status, page, pageSize: PAGE_SIZE });

  const counts: Record<ViewId, number | undefined> = summary.data
    ? {
        open: summary.data.open,
        history: summary.data.resolved + summary.data.rejected + summary.data.withdrawn,
        all: summary.data.total,
      }
    : { open: undefined, history: undefined, all: undefined };

  const selectView = (id: ViewId) => setParams(id === 'open' ? {} : { view: id });

  return (
    <>
      <PageHeader
        title="Disputes"
        description="Track your open disputes and see the outcome of every dispute you've raised."
        actions={
          <LinkButton to="/transactions" icon={<FileSearch aria-hidden className="size-4" />}>
            Dispute a transaction
          </LinkButton>
        }
      />

      <div className="mb-6 grid gap-4 sm:grid-cols-3">
        <StatTile
          label="Open disputes"
          value={summary.data?.open ?? '–'}
          icon={<Inbox className="size-5" />}
          tone="amber"
        />
        <StatTile
          label="Resolved in your favour"
          value={summary.data?.resolved ?? '–'}
          icon={<ShieldCheck className="size-5" />}
          tone="emerald"
        />
        <StatTile
          label="Refunded to you"
          value={summary.data ? formatMoney(summary.data.totalRefunded) : '–'}
          icon={<Wallet className="size-5" />}
        />
      </div>

      <Card className="overflow-hidden">
        <div
          role="tablist"
          aria-label="Dispute views"
          className="flex gap-1 border-b border-slate-200 px-3 pt-2"
        >
          {views.map((v) => {
            const selected = v.id === view.id;
            return (
              <button
                key={v.id}
                type="button"
                role="tab"
                id={`tab-${v.id}`}
                aria-selected={selected}
                aria-controls="disputes-panel"
                onClick={() => selectView(v.id)}
                className={cn(
                  '-mb-px inline-flex items-center gap-2 border-b-2 px-3 py-2.5 text-sm font-medium transition-colors',
                  selected
                    ? 'border-brand-600 text-brand-700'
                    : 'border-transparent text-slate-500 hover:border-slate-300 hover:text-slate-700',
                )}
              >
                {v.label}
                {counts[v.id] !== undefined && (
                  <span
                    className={cn(
                      'rounded-full px-2 py-0.5 text-xs tabular-nums',
                      selected ? 'bg-brand-100 text-brand-800' : 'bg-slate-100 text-slate-600',
                    )}
                  >
                    {counts[v.id]}
                  </span>
                )}
              </button>
            );
          })}
        </div>

        <div id="disputes-panel" role="tabpanel" aria-labelledby={`tab-${view.id}`}>
          {disputes.isError ? (
            <div className="p-5">
              <ErrorState error={disputes.error} onRetry={() => void disputes.refetch()} />
            </div>
          ) : disputes.isPending ? (
            <ListSkeleton />
          ) : disputes.data.items.length === 0 ? (
            <EmptyView view={view.id} />
          ) : (
            <ul className={cn('divide-y divide-slate-100', disputes.isPlaceholderData && 'opacity-60')}>
              {disputes.data.items.map((dispute) => (
                <DisputeRow key={dispute.id} dispute={dispute} />
              ))}
            </ul>
          )}
          {disputes.data && (
            <Pagination
              page={disputes.data.page}
              pageSize={disputes.data.pageSize}
              totalCount={disputes.data.totalCount}
              noun="disputes"
              onPageChange={(next) =>
                setParams({
                  ...(view.id !== 'open' ? { view: view.id } : {}),
                  ...(next > 1 ? { page: String(next) } : {}),
                })
              }
            />
          )}
        </div>
      </Card>
    </>
  );
}

function DisputeRow({ dispute: d }: { dispute: DisputeListItem }) {
  return (
    <li>
      <Link
        to={`/disputes/${d.id}`}
        className="group flex items-center gap-4 px-5 py-4 hover:bg-slate-50 focus-visible:bg-slate-50 focus-visible:outline-none"
      >
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
            <span className="font-medium text-slate-900">{d.merchantName}</span>
            <DisputeStatusBadge status={d.status} />
          </div>
          <p className="mt-1 text-sm text-slate-600">{d.reasonLabel}</p>
          <p className="mt-1 flex flex-wrap gap-x-3 text-xs text-slate-500">
            <span className="font-mono">{d.reference}</span>
            <span>Submitted {formatDate(d.submittedAt)}</span>
            {d.closedAt ? (
              <span>Closed {formatDate(d.closedAt)}</span>
            ) : (
              <span>Updated {formatRelative(d.lastUpdatedAt)}</span>
            )}
          </p>
        </div>
        <span className="text-right font-semibold tabular-nums text-slate-900">{formatMoney(d.amount)}</span>
        <ChevronRight aria-hidden className="size-5 shrink-0 text-slate-300 group-hover:text-slate-500" />
      </Link>
    </li>
  );
}

function EmptyView({ view }: { view: ViewId }) {
  if (view === 'open') {
    return (
      <EmptyState
        icon={<Inbox className="size-6" />}
        title="No open disputes"
        description="If a transaction looks wrong, find it on the Transactions page and select Dispute."
        action={
          <LinkButton
            to="?view=history"
            variant="secondary"
            size="sm"
            icon={<History aria-hidden className="size-4" />}
          >
            View dispute history
          </LinkButton>
        }
      />
    );
  }

  return (
    <EmptyState
      icon={<History className="size-6" />}
      title={view === 'history' ? 'No dispute history yet' : 'No disputes yet'}
      description="Disputes you raise will be kept here, including their outcome."
    />
  );
}

function ListSkeleton() {
  return (
    <div className="divide-y divide-slate-100" aria-busy="true" aria-label="Loading disputes">
      {Array.from({ length: 4 }, (_, index) => (
        <div key={index} className="flex items-center gap-4 px-5 py-5">
          <div className="flex-1 space-y-2">
            <Skeleton className="h-4 w-40" />
            <Skeleton className="h-3 w-64" />
          </div>
          <Skeleton className="h-4 w-20" />
        </div>
      ))}
    </div>
  );
}
