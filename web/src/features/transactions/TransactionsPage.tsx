import { FilterX, Receipt, Search } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { Badge } from '../../components/ui/Badge';
import { LinkButton } from '../../components/ui/Button';
import { Card, PageHeader } from '../../components/ui/Card';
import { EmptyState, ErrorState, Skeleton } from '../../components/ui/Feedback';
import { Input, Select } from '../../components/ui/Form';
import { Pagination } from '../../components/ui/Pagination';
import { useAccounts, useTransactions } from '../../lib/api/queries';
import type { Transaction, TransactionDirection, TransactionQuery } from '../../lib/api/types';
import { cn } from '../../lib/cn';
import { formatDate, formatMoney, formatTime, humanise, localDayToIso } from '../../lib/format';
import { DisputeStatusBadge } from '../disputes/DisputeStatusBadge';

const PAGE_SIZE = 20;
type FilterKey = 'q' | 'account' | 'direction' | 'disputed' | 'from' | 'to' | 'page';

/** All filter state lives in the URL, so a filtered view can be bookmarked, shared and navigated with Back. */
function readFilters(params: URLSearchParams) {
  const direction = params.get('direction');
  return {
    search: params.get('q') ?? '',
    accountId: params.get('account') ?? '',
    direction: (direction === 'Debit' || direction === 'Credit' ? direction : '') as
      TransactionDirection | '',
    disputedOnly: params.get('disputed') === 'true',
    from: params.get('from') ?? '',
    to: params.get('to') ?? '',
    page: Math.max(1, Number(params.get('page')) || 1),
  };
}

export function TransactionsPage() {
  const [params, setParams] = useSearchParams();
  const filters = readFilters(params);
  const [searchDraft, setSearchDraft] = useState(filters.search);
  const searchTimer = useRef<number | undefined>(undefined);
  const accounts = useAccounts();

  const query: TransactionQuery = {
    page: filters.page,
    pageSize: PAGE_SIZE,
    search: filters.search || undefined,
    accountId: filters.accountId || undefined,
    direction: filters.direction || undefined,
    disputed: filters.disputedOnly || undefined,
    from: filters.from ? localDayToIso(filters.from, 'start') : undefined,
    to: filters.to ? localDayToIso(filters.to, 'end') : undefined,
  };
  const transactions = useTransactions(query);

  useEffect(() => () => window.clearTimeout(searchTimer.current), []);

  const update = (changes: Partial<Record<FilterKey, string | null>>) =>
    setParams(
      (previous) => {
        const next = new URLSearchParams(previous);
        for (const [key, value] of Object.entries(changes)) {
          if (value) next.set(key, value);
          else next.delete(key);
        }
        if (!('page' in changes)) next.delete('page');
        return next;
      },
      { replace: true },
    );

  const onSearchChange = (value: string) => {
    setSearchDraft(value);
    window.clearTimeout(searchTimer.current);
    searchTimer.current = window.setTimeout(() => update({ q: value.trim() || null }), 300);
  };

  const hasFilters = Boolean(
    filters.search ||
    filters.accountId ||
    filters.direction ||
    filters.disputedOnly ||
    filters.from ||
    filters.to,
  );

  const clearFilters = () => {
    setSearchDraft('');
    setParams(new URLSearchParams(), { replace: true });
  };

  return (
    <>
      <PageHeader
        title="Transactions"
        description="Find a transaction you don't recognise or that looks wrong, then select Dispute."
      />

      <Card className="mb-4 p-4">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-12">
          <label className="relative lg:col-span-4">
            <span className="sr-only">Search transactions</span>
            <Search
              aria-hidden
              className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-slate-400"
            />
            <Input
              type="search"
              value={searchDraft}
              onChange={(event) => onSearchChange(event.target.value)}
              placeholder="Search merchant, description or reference"
              className="pl-9"
            />
          </label>
          <label className="lg:col-span-2">
            <span className="sr-only">Account</span>
            <Select
              value={filters.accountId}
              onChange={(event) => update({ account: event.target.value || null })}
            >
              <option value="">All accounts</option>
              {accounts.data?.map((account) => (
                <option key={account.id} value={account.id}>
                  {account.name}
                </option>
              ))}
            </Select>
          </label>
          <label className="lg:col-span-2">
            <span className="sr-only">Money in or out</span>
            <Select
              value={filters.direction}
              onChange={(event) => update({ direction: event.target.value || null })}
            >
              <option value="">Money in &amp; out</option>
              <option value="Debit">Money out</option>
              <option value="Credit">Money in</option>
            </Select>
          </label>
          <label className="lg:col-span-2">
            <span className="sr-only">From date</span>
            <Input
              type="date"
              value={filters.from}
              max={filters.to || undefined}
              onChange={(event) => update({ from: event.target.value || null })}
            />
          </label>
          <label className="lg:col-span-2">
            <span className="sr-only">To date</span>
            <Input
              type="date"
              value={filters.to}
              min={filters.from || undefined}
              onChange={(event) => update({ to: event.target.value || null })}
            />
          </label>
        </div>
        <div className="mt-3 flex flex-wrap items-center justify-between gap-3">
          <label className="inline-flex cursor-pointer items-center gap-2 text-sm text-slate-700">
            <input
              type="checkbox"
              checked={filters.disputedOnly}
              onChange={(event) => update({ disputed: event.target.checked ? 'true' : null })}
              className="size-4 rounded border-slate-300 accent-brand-600"
            />
            Only show disputed transactions
          </label>
          {hasFilters && (
            <button
              type="button"
              onClick={clearFilters}
              className="inline-flex items-center gap-1.5 rounded-md px-2 py-1 text-sm font-medium text-slate-600 hover:bg-slate-100"
            >
              <FilterX aria-hidden className="size-4" /> Clear filters
            </button>
          )}
        </div>
      </Card>

      {transactions.isError ? (
        <ErrorState error={transactions.error} onRetry={() => void transactions.refetch()} />
      ) : (
        <Card className="overflow-hidden">
          {transactions.isPending ? (
            <TableSkeleton />
          ) : transactions.data.items.length === 0 ? (
            <EmptyState
              icon={<Receipt className="size-6" />}
              title="No transactions found"
              description={
                hasFilters
                  ? 'Try a different search or clear your filters.'
                  : 'Transactions will appear here.'
              }
            />
          ) : (
            <div
              className={cn(
                'overflow-x-auto transition-opacity',
                transactions.isPlaceholderData && 'opacity-60',
              )}
            >
              <table className="w-full text-left text-sm">
                <caption className="sr-only">Transactions, newest first</caption>
                <thead className="border-b border-slate-200 bg-slate-50/80 text-xs font-medium uppercase tracking-wide text-slate-500">
                  <tr>
                    <th scope="col" className="hidden px-5 py-3 sm:table-cell">
                      Date
                    </th>
                    <th scope="col" className="px-5 py-3">
                      Description
                    </th>
                    <th scope="col" className="hidden px-5 py-3 lg:table-cell">
                      Account
                    </th>
                    <th scope="col" className="px-5 py-3 text-right">
                      Amount
                    </th>
                    <th scope="col" className="px-5 py-3 text-right">
                      <span className="sr-only">Dispute</span>
                    </th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {transactions.data.items.map((transaction) => (
                    <TransactionRow key={transaction.id} transaction={transaction} />
                  ))}
                </tbody>
              </table>
            </div>
          )}
          {transactions.data && (
            <Pagination
              page={transactions.data.page}
              pageSize={transactions.data.pageSize}
              totalCount={transactions.data.totalCount}
              noun="transactions"
              onPageChange={(page) => update({ page: page > 1 ? String(page) : null })}
            />
          )}
        </Card>
      )}
    </>
  );
}

function TransactionRow({ transaction: t }: { transaction: Transaction }) {
  const isCredit = t.direction === 'Credit';
  return (
    <tr className="group hover:bg-slate-50/70">
      <td className="hidden whitespace-nowrap px-5 py-3.5 align-top sm:table-cell">
        <div className="font-medium text-slate-700">{formatDate(t.transactionDate)}</div>
        <div className="text-xs text-slate-400">{formatTime(t.transactionDate)}</div>
      </td>
      <td className="px-5 py-3.5 align-top">
        <div className="font-medium text-slate-900">{t.merchantName}</div>
        <div className="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-1 text-xs text-slate-500">
          <span className="sm:hidden">{formatDate(t.transactionDate)} ·</span>
          <span>{t.description}</span>
          <Badge>{humanise(t.category)}</Badge>
          {t.status === 'Pending' && <Badge tone="warning">Pending</Badge>}
        </div>
      </td>
      <td className="hidden whitespace-nowrap px-5 py-3.5 align-top text-slate-600 lg:table-cell">
        <div>{t.accountName}</div>
        {t.cardLast4 && <div className="text-xs text-slate-400">Card •••• {t.cardLast4}</div>}
      </td>
      <td
        className={cn(
          'whitespace-nowrap px-5 py-3.5 text-right align-top font-semibold tabular-nums',
          isCredit ? 'text-emerald-700' : 'text-slate-900',
        )}
      >
        {formatMoney(t.amount, { sign: isCredit ? 'credit' : 'debit' })}
      </td>
      <td className="whitespace-nowrap px-5 py-3.5 text-right align-top">
        <DisputeCell transaction={t} />
      </td>
    </tr>
  );
}

function DisputeCell({ transaction: t }: { transaction: Transaction }) {
  if (t.dispute && t.dispute.status !== 'Withdrawn') {
    return (
      <Link
        to={`/disputes/${t.dispute.id}`}
        className="inline-flex rounded-full focus-visible:outline-2 focus-visible:outline-brand-600"
        aria-label={`View dispute ${t.dispute.reference}`}
      >
        <DisputeStatusBadge status={t.dispute.status} />
      </Link>
    );
  }

  if (t.canDispute) {
    return (
      <LinkButton
        to={`/transactions/${t.id}/dispute`}
        variant="secondary"
        size="sm"
        aria-label={`Dispute ${t.merchantName} ${formatMoney(t.amount)} on ${formatDate(t.transactionDate)}`}
      >
        Dispute
      </LinkButton>
    );
  }

  if (t.direction === 'Credit') {
    return <span className="text-slate-300">—</span>;
  }

  return (
    <span className="text-xs text-slate-400" title={t.disputeBlockedReason ?? undefined}>
      {t.status === 'Pending' ? 'Not yet cleared' : 'Not disputable'}
      <span className="sr-only">: {t.disputeBlockedReason}</span>
    </span>
  );
}

function TableSkeleton() {
  return (
    <div className="divide-y divide-slate-100" aria-busy="true" aria-label="Loading transactions">
      {Array.from({ length: 8 }, (_, index) => (
        <div key={index} className="flex items-center gap-6 px-5 py-4">
          <Skeleton className="hidden h-4 w-20 sm:block" />
          <div className="flex-1 space-y-2">
            <Skeleton className="h-4 w-48" />
            <Skeleton className="h-3 w-72" />
          </div>
          <Skeleton className="h-4 w-24" />
        </div>
      ))}
    </div>
  );
}
