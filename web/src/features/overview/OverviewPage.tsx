import {
  ArrowRight,
  FileSearch,
  Inbox,
  MessageSquareText,
  PiggyBank,
  ShieldCheck,
  Timer,
  Wallet,
} from 'lucide-react';
import type { ReactNode } from 'react';
import { Link } from 'react-router';
import { LinkButton } from '../../components/ui/Button';
import { Card, CardHeader, PageHeader, StatTile } from '../../components/ui/Card';
import { EmptyState, ErrorState, Skeleton } from '../../components/ui/Feedback';
import {
  useAccounts,
  useDisputeSummary,
  useDisputes,
  useSession,
  useTransactions,
} from '../../lib/api/queries';
import { cn } from '../../lib/cn';
import { formatDate, formatMoney, formatRelative } from '../../lib/format';
import { DisputeStatusBadge } from '../disputes/DisputeStatusBadge';

function greeting(date = new Date()) {
  const hour = date.getHours();
  if (hour < 12) return 'Good morning';
  if (hour < 18) return 'Good afternoon';
  return 'Good evening';
}

export function OverviewPage() {
  const { data: customer } = useSession();
  const accounts = useAccounts();
  const summary = useDisputeSummary();
  const recentTransactions = useTransactions({ page: 1, pageSize: 6 });
  const recentDisputes = useDisputes({ status: 'All', page: 1, pageSize: 4 });

  return (
    <>
      <PageHeader
        title={`${greeting()}, ${customer?.firstName ?? ''}`}
        description="Here's an overview of your accounts and disputes."
        actions={
          <LinkButton to="/transactions" icon={<FileSearch aria-hidden className="size-4" />}>
            Dispute a transaction
          </LinkButton>
        }
      />

      <section aria-label="Accounts" className="mb-6 grid gap-4 md:grid-cols-2">
        {accounts.isError ? (
          <ErrorState error={accounts.error} onRetry={() => void accounts.refetch()} />
        ) : accounts.isPending ? (
          <>
            <Skeleton className="h-32 rounded-2xl" />
            <Skeleton className="h-32 rounded-2xl" />
          </>
        ) : (
          accounts.data.map((account, index) => (
            <div
              key={account.id}
              className={cn(
                'relative overflow-hidden rounded-2xl p-5 text-white shadow-sm',
                index === 0
                  ? 'bg-gradient-to-br from-brand-800 to-brand-600'
                  : 'bg-gradient-to-br from-slate-800 to-slate-600',
              )}
            >
              <div aria-hidden className="absolute -right-10 -top-10 size-40 rounded-full bg-white/10" />
              <div className="relative flex items-center justify-between">
                <p className="font-medium">{account.name}</p>
                {account.type === 'Savings' ? (
                  <PiggyBank aria-hidden className="size-5 opacity-80" />
                ) : (
                  <Wallet aria-hidden className="size-5 opacity-80" />
                )}
              </div>
              <p className="relative mt-1 font-mono text-sm text-white/70">{account.maskedAccountNumber}</p>
              <p className="relative mt-4 text-xs uppercase tracking-wide text-white/70">Available balance</p>
              <p className="relative text-3xl font-semibold tabular-nums tracking-tight">
                {formatMoney(account.balance)}
              </p>
            </div>
          ))
        )}
      </section>

      <section aria-label="Dispute summary" className="mb-6 grid gap-4 sm:grid-cols-3">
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
      </section>

      <div className="grid items-start gap-6 lg:grid-cols-[1.4fr_1fr]">
        <Card>
          <CardHeader
            title="Recent transactions"
            action={
              <Link
                to="/transactions"
                className="inline-flex items-center gap-1 text-sm font-medium text-brand-700 hover:underline"
              >
                View all <ArrowRight aria-hidden className="size-4" />
              </Link>
            }
          />
          {recentTransactions.isError ? (
            <div className="p-5">
              <ErrorState
                error={recentTransactions.error}
                onRetry={() => void recentTransactions.refetch()}
              />
            </div>
          ) : (
            <ul className="divide-y divide-slate-100">
              {(recentTransactions.data?.items ?? []).map((t) => (
                <li key={t.id} className="flex items-center justify-between gap-4 px-5 py-3">
                  <div className="min-w-0">
                    <p className="truncate text-sm font-medium text-slate-900">{t.merchantName}</p>
                    <p className="text-xs text-slate-500">
                      {formatDate(t.transactionDate)}
                      {t.status === 'Pending' && ' · Pending'}
                    </p>
                  </div>
                  <span
                    className={cn(
                      'text-sm font-semibold tabular-nums',
                      t.direction === 'Credit' ? 'text-emerald-700' : 'text-slate-900',
                    )}
                  >
                    {formatMoney(t.amount, { sign: t.direction === 'Credit' ? 'credit' : 'debit' })}
                  </span>
                </li>
              ))}
              {recentTransactions.isPending &&
                Array.from({ length: 5 }, (_, i) => (
                  <li key={i} className="px-5 py-3">
                    <Skeleton className="h-8" />
                  </li>
                ))}
            </ul>
          )}
        </Card>

        <div className="space-y-6">
          <Card>
            <CardHeader
              title="Dispute activity"
              action={
                <Link
                  to="/disputes"
                  className="inline-flex items-center gap-1 text-sm font-medium text-brand-700 hover:underline"
                >
                  View all <ArrowRight aria-hidden className="size-4" />
                </Link>
              }
            />
            {recentDisputes.data?.items.length === 0 ? (
              <EmptyState
                icon={<Inbox className="size-6" />}
                title="No disputes yet"
                description="Disputes you raise will appear here."
              />
            ) : (
              <ul className="divide-y divide-slate-100">
                {(recentDisputes.data?.items ?? []).map((d) => (
                  <li key={d.id}>
                    <Link
                      to={`/disputes/${d.id}`}
                      className="flex items-center justify-between gap-3 px-5 py-3 hover:bg-slate-50"
                    >
                      <div className="min-w-0">
                        <p className="truncate text-sm font-medium text-slate-900">{d.merchantName}</p>
                        <p className="text-xs text-slate-500">Updated {formatRelative(d.lastUpdatedAt)}</p>
                      </div>
                      <DisputeStatusBadge status={d.status} />
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </Card>

          <Card className="p-5">
            <h2 className="font-semibold text-slate-900">How disputes work</h2>
            <ol className="mt-4 space-y-4 text-sm">
              <HowItWorksStep icon={<FileSearch className="size-4" />} title="Find the transaction">
                Search your transactions and select Dispute.
              </HowItWorksStep>
              <HowItWorksStep icon={<MessageSquareText className="size-4" />} title="Tell us what went wrong">
                You'll get a reference number and a confirmation straight away.
              </HowItWorksStep>
              <HowItWorksStep icon={<Timer className="size-4" />} title="Track progress">
                Follow every step here. Successful disputes are refunded automatically.
              </HowItWorksStep>
            </ol>
          </Card>
        </div>
      </div>
    </>
  );
}

function HowItWorksStep({ icon, title, children }: { icon: ReactNode; title: string; children: ReactNode }) {
  return (
    <li className="flex gap-3">
      <span
        aria-hidden
        className="grid size-8 shrink-0 place-items-center rounded-lg bg-brand-50 text-brand-600"
      >
        {icon}
      </span>
      <div>
        <p className="font-medium text-slate-800">{title}</p>
        <p className="text-slate-500">{children}</p>
      </div>
    </li>
  );
}
