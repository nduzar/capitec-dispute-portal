import { zodResolver } from '@hookform/resolvers/zod';
import { ArrowLeft, CreditCard, Send } from 'lucide-react';
import type { ReactNode } from 'react';
import { useForm, useWatch } from 'react-hook-form';
import { Link, useNavigate, useParams } from 'react-router';
import { toast } from 'sonner';
import { z } from 'zod';
import { Button, LinkButton } from '../../components/ui/Button';
import { Card, CardHeader, PageHeader } from '../../components/ui/Card';
import { Alert, ErrorState, PageLoader } from '../../components/ui/Feedback';
import { Field, Textarea } from '../../components/ui/Form';
import { ApiError } from '../../lib/api/client';
import { useCreateDispute, useDisputeReasons, useTransaction } from '../../lib/api/queries';
import type { DisputeReason, Transaction } from '../../lib/api/types';
import { cn } from '../../lib/cn';
import { formatDateTime, formatMoney, humanise } from '../../lib/format';

const MIN_DESCRIPTION = 10;
const MAX_DESCRIPTION = 1000;

const REASONS = [
  'UnauthorisedTransaction',
  'DuplicateCharge',
  'IncorrectAmount',
  'GoodsOrServicesNotReceived',
  'CancelledSubscription',
  'Other',
] as const satisfies readonly DisputeReason[];

// Mirrors the server-side rules for instant feedback; the API remains the authority.
const disputeSchema = z.object({
  reason: z.enum(REASONS, { error: 'Choose the reason that best describes the problem' }),
  description: z
    .string()
    .trim()
    .min(MIN_DESCRIPTION, `Please give us a little more detail (at least ${MIN_DESCRIPTION} characters)`)
    .max(MAX_DESCRIPTION, `Please keep your description under ${MAX_DESCRIPTION} characters`),
  confirmed: z.boolean().refine((value) => value, 'Please confirm that the information is correct'),
});

type DisputeFormInput = z.input<typeof disputeSchema>;
type DisputeFormOutput = z.output<typeof disputeSchema>;

export function CreateDisputePage() {
  const { transactionId = '' } = useParams();
  const transaction = useTransaction(transactionId);

  return (
    <>
      <Link
        to="/transactions"
        className="mb-4 inline-flex items-center gap-1.5 text-sm font-medium text-slate-600 hover:text-slate-900"
      >
        <ArrowLeft aria-hidden className="size-4" /> Back to transactions
      </Link>
      <PageHeader
        title="Dispute a transaction"
        description="Tell us what went wrong. We'll send you a confirmation and keep you updated until it's resolved."
      />

      {transaction.isPending ? (
        <PageLoader label="Loading transaction" />
      ) : transaction.isError ? (
        transaction.error instanceof ApiError && transaction.error.status === 404 ? (
          <Alert tone="danger" title="Transaction not found">
            We couldn't find this transaction on your accounts.
          </Alert>
        ) : (
          <ErrorState error={transaction.error} onRetry={() => void transaction.refetch()} />
        )
      ) : (
        <div className="grid items-start gap-6 lg:grid-cols-[1fr_22rem]">
          <div className="order-2 lg:order-1">
            {transaction.data.canDispute ? (
              <DisputeForm transaction={transaction.data} />
            ) : (
              <Alert
                tone="warning"
                title="This transaction can't be disputed"
                action={
                  transaction.data.dispute && (
                    <LinkButton to={`/disputes/${transaction.data.dispute.id}`} variant="secondary" size="sm">
                      View dispute
                    </LinkButton>
                  )
                }
              >
                {transaction.data.disputeBlockedReason}
              </Alert>
            )}
          </div>
          <div className="order-1 lg:order-2">
            <TransactionSummary transaction={transaction.data} />
          </div>
        </div>
      )}
    </>
  );
}

function DisputeForm({ transaction }: { transaction: Transaction }) {
  const navigate = useNavigate();
  const reasons = useDisputeReasons();
  const createDispute = useCreateDispute();

  const {
    register,
    handleSubmit,
    control,
    setError,
    formState: { errors },
  } = useForm<DisputeFormInput, unknown, DisputeFormOutput>({
    resolver: zodResolver(disputeSchema),
    defaultValues: { description: '', confirmed: false },
  });

  const descriptionLength = useWatch({ control, name: 'description' })?.length ?? 0;

  // mutateAsync (not mutate + callbacks): its promise settles even if this form unmounts meanwhile,
  // e.g. when refetched data marks the transaction as disputed, so the customer always lands on the dispute.
  const onSubmit = handleSubmit(async (values) => {
    try {
      const dispute = await createDispute.mutateAsync({
        transactionId: transaction.id,
        reason: values.reason,
        description: values.description,
      });
      toast.success(`Dispute ${dispute.reference} submitted`, {
        description: "We've sent a confirmation to your e-mail address.",
      });
      navigate(`/disputes/${dispute.id}`, { state: { justCreated: true } });
    } catch (error) {
      if (!(error instanceof ApiError)) return;
      for (const [field, messages] of Object.entries(error.fieldErrors)) {
        const name = field.charAt(0).toLowerCase() + field.slice(1);
        if ((name === 'reason' || name === 'description') && messages[0]) {
          setError(name, { message: messages[0] });
        }
      }
    }
  });

  const serverError =
    createDispute.error instanceof ApiError && Object.keys(createDispute.error.fieldErrors).length > 0
      ? null
      : createDispute.error?.message;

  return (
    <Card>
      <CardHeader title="What went wrong?" description="Choose the option that best describes the problem." />
      <form onSubmit={onSubmit} noValidate className="space-y-6 p-5">
        {serverError && (
          <Alert tone="danger" title="We couldn't submit your dispute">
            {serverError}
          </Alert>
        )}

        <fieldset aria-describedby={errors.reason ? 'reason-error' : undefined}>
          <legend className="sr-only">Reason for dispute</legend>
          {reasons.isPending ? (
            <PageLoader label="Loading reasons" />
          ) : reasons.isError ? (
            <ErrorState error={reasons.error} onRetry={() => void reasons.refetch()} />
          ) : (
            <div className="grid gap-3 sm:grid-cols-2">
              {reasons.data.map((reason) => (
                <label
                  key={reason.code}
                  className={cn(
                    'flex cursor-pointer gap-3 rounded-xl border p-4 transition-colors',
                    'border-slate-200 hover:border-slate-300 has-[:checked]:border-brand-500 has-[:checked]:bg-brand-50/50 has-[:checked]:ring-1 has-[:checked]:ring-brand-500',
                    'has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-brand-600',
                  )}
                >
                  <input
                    type="radio"
                    value={reason.code}
                    className="mt-1 size-4 accent-brand-600"
                    {...register('reason')}
                  />
                  <span>
                    <span className="block text-sm font-medium text-slate-900">{reason.label}</span>
                    <span className="mt-0.5 block text-xs leading-relaxed text-slate-500">
                      {reason.description}
                    </span>
                  </span>
                </label>
              ))}
            </div>
          )}
          {errors.reason && (
            <p id="reason-error" className="mt-2 text-xs font-medium text-rose-600">
              {errors.reason.message}
            </p>
          )}
        </fieldset>

        <Field
          label="Describe the problem"
          hint={
            <>
              Include anything that helps us investigate, such as order numbers or when you cancelled.{' '}
              <span className="tabular-nums">
                {descriptionLength}/{MAX_DESCRIPTION}
              </span>
            </>
          }
          error={errors.description?.message}
        >
          {({ id, describedBy, invalid }) => (
            <Textarea
              id={id}
              aria-describedby={describedBy}
              invalid={invalid}
              rows={5}
              maxLength={MAX_DESCRIPTION}
              placeholder="e.g. I was charged twice for order #10293 on 14 November."
              {...register('description')}
            />
          )}
        </Field>

        <div>
          <label className="flex cursor-pointer items-start gap-3 text-sm text-slate-700">
            <input
              type="checkbox"
              className="mt-0.5 size-4 rounded border-slate-300 accent-brand-600"
              aria-invalid={Boolean(errors.confirmed) || undefined}
              {...register('confirmed')}
            />
            I confirm that the information I've provided is true and correct, and I understand that a refund
            may be reversed if the dispute is found to be invalid.
          </label>
          {errors.confirmed && (
            <p className="mt-2 text-xs font-medium text-rose-600">{errors.confirmed.message}</p>
          )}
        </div>

        <div className="flex flex-col-reverse gap-2 border-t border-slate-100 pt-5 sm:flex-row sm:justify-end">
          <LinkButton to="/transactions" variant="ghost">
            Cancel
          </LinkButton>
          <Button
            type="submit"
            loading={createDispute.isPending}
            icon={<Send aria-hidden className="size-4" />}
          >
            Submit dispute
          </Button>
        </div>
      </form>
    </Card>
  );
}

function TransactionSummary({ transaction: t }: { transaction: Transaction }) {
  return (
    <Card className="overflow-hidden">
      <div className="bg-gradient-to-br from-brand-700 to-brand-600 p-5 text-white">
        <p className="text-sm text-brand-100">Transaction</p>
        <p className="mt-1 text-lg font-semibold">{t.merchantName}</p>
        <p className="mt-3 text-3xl font-semibold tabular-nums tracking-tight">{formatMoney(t.amount)}</p>
      </div>
      <dl className="divide-y divide-slate-100 text-sm">
        <SummaryRow label="Date" value={formatDateTime(t.transactionDate)} />
        <SummaryRow label="Description" value={t.description} />
        <SummaryRow label="Category" value={humanise(t.category)} />
        <SummaryRow label="Account" value={t.accountName} />
        {t.cardLast4 && (
          <SummaryRow
            label="Card"
            value={
              <span className="inline-flex items-center gap-1.5">
                <CreditCard aria-hidden className="size-4 text-slate-400" /> •••• {t.cardLast4}
              </span>
            }
          />
        )}
        <SummaryRow label="Reference" value={<span className="font-mono text-xs">{t.reference}</span>} />
      </dl>
    </Card>
  );
}

function SummaryRow({ label, value }: { label: string; value: ReactNode }) {
  return (
    <div className="flex justify-between gap-4 px-5 py-3">
      <dt className="text-slate-500">{label}</dt>
      <dd className="text-right font-medium text-slate-800">{value}</dd>
    </div>
  );
}
