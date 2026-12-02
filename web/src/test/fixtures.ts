import type {
  Account,
  AppNotification,
  CustomerProfile,
  DisputeDetails,
  DisputeListItem,
  DisputeReasonOption,
  DisputeSummary,
  PagedResult,
  Transaction,
} from '../lib/api/types';

export const profile: CustomerProfile = {
  id: 'cust-1',
  firstName: 'Thandi',
  lastName: 'Mokoena',
  email: 'thandi.mokoena@example.com',
};

export const accounts: Account[] = [
  {
    id: 'acc-1',
    name: 'Everyday Account',
    maskedAccountNumber: '•••• 4881',
    type: 'Transactional',
    balance: 53424.39,
    currency: 'ZAR',
  },
  {
    id: 'acc-2',
    name: 'Savings Pocket',
    maskedAccountNumber: '•••• 4899',
    type: 'Savings',
    balance: 30411.9,
    currency: 'ZAR',
  },
];

export function transaction(overrides: Partial<Transaction> = {}): Transaction {
  return {
    id: 'tx-1',
    accountId: 'acc-1',
    accountName: 'Everyday Account',
    reference: 'A26111400001',
    merchantName: 'Takealot.com',
    description: 'Takealot.com online purchase',
    category: 'Shopping',
    channel: 'Online',
    direction: 'Debit',
    amount: 1249,
    currency: 'ZAR',
    status: 'Posted',
    transactionDate: '2026-11-14T12:02:00Z',
    cardLast4: '4821',
    dispute: null,
    canDispute: true,
    disputeBlockedReason: null,
    ...overrides,
  };
}

export const reasons: DisputeReasonOption[] = [
  {
    code: 'UnauthorisedTransaction',
    label: "I didn't make this transaction",
    description: 'Card used without permission.',
  },
  {
    code: 'DuplicateCharge',
    label: 'I was charged more than once',
    description: 'The same purchase appears twice.',
  },
  { code: 'IncorrectAmount', label: 'The amount is wrong', description: 'Charged a different amount.' },
  {
    code: 'GoodsOrServicesNotReceived',
    label: "I didn't receive what I paid for",
    description: 'Never delivered.',
  },
  {
    code: 'CancelledSubscription',
    label: 'I cancelled this subscription',
    description: 'Charged after cancelling.',
  },
  { code: 'Other', label: 'Something else', description: 'Tell us in your own words.' },
];

export function disputeDetails(overrides: Partial<DisputeDetails> = {}): DisputeDetails {
  return {
    id: 'dsp-1',
    reference: 'DSP-261202-BNGPD',
    status: 'UnderReview',
    reason: 'DuplicateCharge',
    reasonLabel: 'I was charged more than once',
    description: 'I was charged twice for the same order.',
    amount: 1249,
    currency: 'ZAR',
    submittedAt: '2026-12-02T11:44:36Z',
    lastUpdatedAt: '2026-12-02T11:44:59Z',
    closedAt: null,
    resolutionNote: null,
    refundTransactionId: null,
    canWithdraw: true,
    transaction: {
      id: 'tx-1',
      reference: 'A26111400001',
      merchantName: 'Takealot.com',
      description: 'Takealot.com online purchase',
      category: 'Shopping',
      channel: 'Online',
      transactionDate: '2026-11-14T12:02:00Z',
      accountName: 'Everyday Account',
      cardLast4: '4821',
    },
    history: [
      {
        id: 'h1',
        fromStatus: null,
        toStatus: 'Submitted',
        actor: 'Customer',
        note: 'Dispute submitted.',
        occurredAt: '2026-12-02T11:44:36Z',
      },
      {
        id: 'h2',
        fromStatus: 'Submitted',
        toStatus: 'UnderReview',
        actor: 'DisputesTeam',
        note: 'A disputes analyst is reviewing your claim.',
        occurredAt: '2026-12-02T11:44:59Z',
      },
    ],
    ...overrides,
  };
}

export function disputeListItem(overrides: Partial<DisputeListItem> = {}): DisputeListItem {
  return {
    id: 'dsp-1',
    reference: 'DSP-261202-BNGPD',
    status: 'Resolved',
    reason: 'DuplicateCharge',
    reasonLabel: 'I was charged more than once',
    amount: 1249,
    currency: 'ZAR',
    submittedAt: '2026-11-20T09:00:00Z',
    lastUpdatedAt: '2026-11-25T09:00:00Z',
    closedAt: '2026-11-25T09:00:00Z',
    transactionId: 'tx-1',
    merchantName: 'Takealot.com',
    transactionDate: '2026-11-14T12:02:00Z',
    ...overrides,
  };
}

export const summary: DisputeSummary = {
  open: 0,
  resolved: 1,
  rejected: 1,
  withdrawn: 1,
  total: 3,
  totalRefunded: 3450,
  currency: 'ZAR',
};

export function notification(overrides: Partial<AppNotification> = {}): AppNotification {
  return {
    id: 'n-1',
    title: 'Dispute DSP-261202-BNGPD received',
    message: "We've received your dispute for R 1 249.00 at Takealot.com.",
    disputeId: 'dsp-1',
    createdAt: new Date().toISOString(),
    isRead: false,
    deliveryStatus: 'Sent',
    deliveredAt: new Date().toISOString(),
    ...overrides,
  };
}

export function paged<T>(items: T[], page = 1, pageSize = 20, totalCount = items.length): PagedResult<T> {
  const totalPages = Math.ceil(totalCount / pageSize);
  return {
    items,
    page,
    pageSize,
    totalCount,
    totalPages,
    hasNextPage: page < totalPages,
    hasPreviousPage: page > 1,
  };
}

export const problem = (
  status: number,
  detail: string,
  code?: string,
  errors?: Record<string, string[]>,
) => ({
  type: 'https://tools.ietf.org/html/rfc9110',
  title: 'Error',
  status,
  detail,
  code,
  errors,
});
