import { ArrowLeft, Check, CircleSlash, Clock, CreditCard, FileText, Search, Undo2, X } from 'lucide-react';
import { useState, type ReactNode } from 'react';
import { Link, useLocation, useParams } from 'react-router';
import { toast } from 'sonner';
import { Button } from '../../components/ui/Button';
import { Card, CardHeader } from '../../components/ui/Card';
import { Alert, ErrorState, PageLoader } from '../../components/ui/Feedback';
import { Dialog } from '../../components/ui/Dialog';
import { Field, Textarea } from '../../components/ui/Form';
import { ApiError } from '../../lib/api/client';
import { isOpenDispute, useDispute, useWithdrawDispute } from '../../lib/api/queries';
import type { DisputeDetails, DisputeHistoryEntry, DisputeStatus } from '../../lib/api/types';
import { cn } from '../../lib/cn';
import { formatDateTime, formatMoney, humanise } from '../../lib/format';
import { actorLabel, disputeStatusMeta } from './disputeStatus';
import { DisputeStatusBadge } from './DisputeStatusBadge';

export function DisputeDetailPage() {
  const { disputeId = '' } = useParams();
  const location = useLocation();
  const justCreated = (location.state as { justCreated?: boolean } | null)?.justCreated === true;
  const dispute = useDispute(disputeId);

  return (
    <>
      <Link
        to="/disputes"
        className="mb-4 inline-flex items-center gap-1.5 text-sm font-medium text-slate-600 hover:text-slate-900"
      >
        <ArrowLeft aria-hidden className="size-4" /> All disputes
      </Link>

      {dispute.isPending ? (
        <PageLoader label="Loading dispute" />
      ) : dispute.isError ? (
        dispute.error instanceof ApiError && dispute.error.status === 404 ? (
          <Alert tone="danger" title="Dispute not found">
            This dispute doesn't exist or isn't linked to your profile.
          </Alert>
        ) : (
          <ErrorState error={dispute.error} onRetry={() => void dispute.refetch()} />
        )
      ) : (
        <DisputeDetail dispute={dispute.data} justCreated={justCreated} />
      )}
    </>
  );
}

function DisputeDetail({ dispute: d, justCreated }: { dispute: DisputeDetails; justCreated: boolean }) {
  const [withdrawOpen, setWithdrawOpen] = useState(false);
  const open = isOpenDispute(d.status);

  return (
    <div className="space-y-6">
      {justCreated && (
        <Alert tone="success" title="Your dispute has been submitted">
          Your reference number is <strong className="font-mono">{d.reference}</strong>. We've sent a
          confirmation to your e-mail address and will notify you at every step.
        </Alert>
      )}

      <Card className="p-5 sm:p-6">
        <div className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
          <div>
            <div className="flex flex-wrap items-center gap-3">
              <h1 className="text-2xl font-semibold tracking-tight text-slate-900">
                {d.transaction.merchantName}
              </h1>
              <DisputeStatusBadge status={d.status} />
            </div>
            <p className="mt-1 text-sm text-slate-500">
              Dispute <span className="font-mono font-medium text-slate-700">{d.reference}</span> ·{' '}
              {d.reasonLabel}
            </p>
          </div>
          <div className="sm:text-right">
            <p className="text-3xl font-semibold tabular-nums tracking-tight text-slate-900">
              {formatMoney(d.amount)}
            </p>
            {open && (
              <p className="mt-1 inline-flex items-center gap-1.5 text-xs text-slate-500">
                <span aria-hidden className="relative flex size-2">
                  <span className="absolute inline-flex size-full animate-ping rounded-full bg-emerald-400 opacity-75" />
                  <span className="relative inline-flex size-2 rounded-full bg-emerald-500" />
                </span>
                Updates automatically
              </p>
            )}
          </div>
        </div>
        <ProgressTracker dispute={d} />
      </Card>

      <div className="grid items-start gap-6 lg:grid-cols-[1fr_22rem]">
        <div className="space-y-6">
          {!open && <Outcome dispute={d} />}

          <Card>
            <CardHeader title="Timeline" description="Every step of your dispute, as it happened." />
            <ol className="px-5 py-5">
              {d.history.map((entry, index) => (
                <TimelineEntry key={entry.id} entry={entry} isLast={index === d.history.length - 1} />
              ))}
            </ol>
          </Card>
        </div>

        <div className="space-y-6">
          <Card>
            <CardHeader title="Your claim" />
            <div className="space-y-3 px-5 py-4 text-sm">
              <p className="font-medium text-slate-800">{d.reasonLabel}</p>
              <blockquote className="whitespace-pre-line border-l-2 border-slate-200 pl-3 text-slate-600">
                {d.description}
              </blockquote>
              <p className="text-xs text-slate-500">Submitted {formatDateTime(d.submittedAt)}</p>
            </div>
          </Card>

          <Card>
            <CardHeader title="Disputed transaction" />
            <dl className="divide-y divide-slate-100 text-sm">
              <DetailRow label="Merchant" value={d.transaction.merchantName} />
              <DetailRow label="Date" value={formatDateTime(d.transaction.transactionDate)} />
              <DetailRow label="Category" value={humanise(d.transaction.category)} />
              <DetailRow label="Account" value={d.transaction.accountName} />
              {d.transaction.cardLast4 && (
                <DetailRow
                  label="Card"
                  value={
                    <span className="inline-flex items-center gap-1.5">
                      <CreditCard aria-hidden className="size-4 text-slate-400" />
                      •••• {d.transaction.cardLast4}
                    </span>
                  }
                />
              )}
              <DetailRow
                label="Reference"
                value={<span className="font-mono text-xs">{d.transaction.reference}</span>}
              />
            </dl>
          </Card>

          {d.canWithdraw && (
            <Card className="p-5">
              <p className="text-sm font-medium text-slate-900">Resolved it yourself?</p>
              <p className="mt-1 text-sm text-slate-500">
                If the merchant has already refunded you, you can withdraw this dispute.
              </p>
              <Button
                variant="secondary"
                className="mt-4 w-full"
                onClick={() => setWithdrawOpen(true)}
                icon={<Undo2 aria-hidden className="size-4" />}
              >
                Withdraw dispute
              </Button>
            </Card>
          )}
        </div>
      </div>

      <WithdrawDialog dispute={d} open={withdrawOpen} onClose={() => setWithdrawOpen(false)} />
    </div>
  );
}

const STEPS = ['Submitted', 'Under review', 'Outcome'] as const;

function ProgressTracker({ dispute: d }: { dispute: DisputeDetails }) {
  const reached = new Set(d.history.map((h) => h.toStatus));
  const finalStatus: DisputeStatus | null =
    d.status === 'Submitted' || d.status === 'UnderReview' ? null : d.status;
  const withdrawnEarly = d.status === 'Withdrawn' && !reached.has('UnderReview');

  const steps = STEPS.map((label, index) => {
    if (index === 0) return { label, state: 'done' as const };
    if (index === 1) {
      if (withdrawnEarly) return { label, state: 'skipped' as const };
      return { label, state: reached.has('UnderReview') ? ('done' as const) : ('current' as const) };
    }
    if (finalStatus) {
      return {
        label: disputeStatusMeta[finalStatus].label,
        state:
          finalStatus === 'Resolved'
            ? ('done' as const)
            : finalStatus === 'Rejected'
              ? ('failed' as const)
              : ('cancelled' as const),
      };
    }
    return { label, state: reached.has('UnderReview') ? ('current' as const) : ('upcoming' as const) };
  });

  return (
    <ol aria-label="Dispute progress" className="mt-6 grid grid-cols-3 gap-2">
      {steps.map((step, index) => (
        <li
          key={index}
          className="flex flex-col gap-2"
          aria-current={step.state === 'current' ? 'step' : undefined}
        >
          <div
            className={cn(
              'h-1.5 rounded-full',
              step.state === 'done' && 'bg-emerald-500',
              step.state === 'current' && 'bg-amber-400',
              step.state === 'failed' && 'bg-rose-500',
              (step.state === 'upcoming' || step.state === 'skipped' || step.state === 'cancelled') &&
                'bg-slate-200',
            )}
          />
          <span
            className={cn(
              'text-xs font-medium sm:text-sm',
              step.state === 'upcoming' || step.state === 'skipped' ? 'text-slate-400' : 'text-slate-700',
            )}
          >
            {step.label}
          </span>
        </li>
      ))}
    </ol>
  );
}

const timelineIcon: Record<DisputeStatus, { icon: ReactNode; className: string }> = {
  Submitted: { icon: <FileText className="size-4" />, className: 'bg-sky-100 text-sky-700' },
  UnderReview: { icon: <Search className="size-4" />, className: 'bg-amber-100 text-amber-700' },
  Resolved: { icon: <Check className="size-4" />, className: 'bg-emerald-100 text-emerald-700' },
  Rejected: { icon: <X className="size-4" />, className: 'bg-rose-100 text-rose-700' },
  Withdrawn: { icon: <CircleSlash className="size-4" />, className: 'bg-slate-200 text-slate-600' },
};

function TimelineEntry({ entry, isLast }: { entry: DisputeHistoryEntry; isLast: boolean }) {
  const style = timelineIcon[entry.toStatus];
  return (
    <li className="relative flex gap-4 pb-6 last:pb-0">
      {!isLast && (
        <span
          aria-hidden
          className="absolute left-4 top-9 -ml-px h-[calc(100%-2.25rem)] w-0.5 bg-slate-200"
        />
      )}
      <span
        aria-hidden
        className={cn('grid size-8 shrink-0 place-items-center rounded-full', style.className)}
      >
        {style.icon}
      </span>
      <div className="min-w-0 flex-1 pt-1">
        <p className="text-sm font-medium text-slate-900">{disputeStatusMeta[entry.toStatus].label}</p>
        <p className="mt-0.5 text-sm text-slate-600">{entry.note}</p>
        <p className="mt-1 flex items-center gap-1.5 text-xs text-slate-500">
          <Clock aria-hidden className="size-3.5" />
          <time dateTime={entry.occurredAt}>{formatDateTime(entry.occurredAt)}</time> ·{' '}
          {actorLabel[entry.actor]}
        </p>
      </div>
    </li>
  );
}

function Outcome({ dispute: d }: { dispute: DisputeDetails }) {
  if (d.status === 'Resolved') {
    return (
      <Alert tone="success" title={`Resolved in your favour — ${formatMoney(d.amount)} refunded`}>
        {d.resolutionNote} The refund appears on your {d.transaction.accountName} as “Dispute refund”.
      </Alert>
    );
  }
  if (d.status === 'Rejected') {
    return (
      <Alert tone="danger" title="This dispute was declined">
        {d.resolutionNote}
      </Alert>
    );
  }
  return (
    <Alert tone="info" title="You withdrew this dispute">
      No further action will be taken. If the problem comes back, you can dispute the transaction again.
    </Alert>
  );
}

function DetailRow({ label, value }: { label: string; value: ReactNode }) {
  return (
    <div className="flex justify-between gap-4 px-5 py-3">
      <dt className="text-slate-500">{label}</dt>
      <dd className="text-right font-medium text-slate-800">{value}</dd>
    </div>
  );
}

function WithdrawDialog({
  dispute,
  open,
  onClose,
}: {
  dispute: DisputeDetails;
  open: boolean;
  onClose: () => void;
}) {
  const [reason, setReason] = useState('');
  const withdraw = useWithdrawDispute(dispute.id);

  const close = () => {
    withdraw.reset();
    setReason('');
    onClose();
  };

  const confirm = () =>
    withdraw.mutate(reason, {
      onSuccess: () => {
        toast.success(`Dispute ${dispute.reference} withdrawn`);
        close();
      },
    });

  return (
    <Dialog
      open={open}
      onClose={close}
      title="Withdraw this dispute?"
      description="We'll stop investigating. You can dispute the transaction again later if you need to."
      footer={
        <>
          <Button variant="secondary" onClick={close}>
            Keep dispute
          </Button>
          <Button variant="danger" onClick={confirm} loading={withdraw.isPending}>
            Withdraw dispute
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        {withdraw.error && <Alert tone="danger">{withdraw.error.message}</Alert>}
        <Field label="Reason (optional)" hint="For example: the merchant refunded me directly.">
          {({ id, describedBy }) => (
            <Textarea
              id={id}
              aria-describedby={describedBy}
              rows={3}
              maxLength={500}
              value={reason}
              onChange={(event) => setReason(event.target.value)}
            />
          )}
        </Field>
      </div>
    </Dialog>
  );
}
