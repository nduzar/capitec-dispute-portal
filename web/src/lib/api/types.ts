// Mirrors the API contract (see /openapi/v1.json). Enums travel as strings.

export type DisputeStatus = 'Submitted' | 'UnderReview' | 'Resolved' | 'Rejected' | 'Withdrawn';

export type DisputeReason =
  | 'UnauthorisedTransaction'
  | 'DuplicateCharge'
  | 'IncorrectAmount'
  | 'GoodsOrServicesNotReceived'
  | 'CancelledSubscription'
  | 'Other';

export type DisputeActor = 'Customer' | 'DisputesTeam' | 'System';

export type TransactionDirection = 'Debit' | 'Credit';
export type TransactionStatus = 'Pending' | 'Posted';
export type TransactionChannel = 'Card' | 'Online' | 'DebitOrder' | 'Eft' | 'Atm' | 'Internal';
export type TransactionCategory =
  | 'Groceries'
  | 'Fuel'
  | 'Dining'
  | 'Shopping'
  | 'Subscriptions'
  | 'Utilities'
  | 'Insurance'
  | 'Transport'
  | 'Transfers'
  | 'Income'
  | 'Cash'
  | 'Entertainment'
  | 'Health'
  | 'Refunds';

export type NotificationDeliveryStatus = 'Pending' | 'Sent' | 'Failed';

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNextPage: boolean;
  hasPreviousPage: boolean;
}

export interface CustomerProfile {
  id: string;
  firstName: string;
  lastName: string;
  email: string;
}

export interface Account {
  id: string;
  name: string;
  maskedAccountNumber: string;
  type: 'Transactional' | 'Savings';
  balance: number;
  currency: string;
}

export interface TransactionDisputeSummary {
  id: string;
  reference: string;
  status: DisputeStatus;
}

export interface Transaction {
  id: string;
  accountId: string;
  accountName: string;
  reference: string;
  merchantName: string;
  description: string;
  category: TransactionCategory;
  channel: TransactionChannel;
  direction: TransactionDirection;
  amount: number;
  currency: string;
  status: TransactionStatus;
  transactionDate: string;
  cardLast4: string | null;
  dispute: TransactionDisputeSummary | null;
  canDispute: boolean;
  disputeBlockedReason: string | null;
}

export interface TransactionQuery {
  page?: number;
  pageSize?: number;
  accountId?: string;
  from?: string;
  to?: string;
  search?: string;
  direction?: TransactionDirection;
  disputed?: boolean;
}

export type DisputeStatusFilter = 'All' | 'Open' | 'Closed';

export interface DisputeQuery {
  status?: DisputeStatusFilter;
  page?: number;
  pageSize?: number;
}

export interface DisputeReasonOption {
  code: DisputeReason;
  label: string;
  description: string;
}

export interface DisputeListItem {
  id: string;
  reference: string;
  status: DisputeStatus;
  reason: DisputeReason;
  reasonLabel: string;
  amount: number;
  currency: string;
  submittedAt: string;
  lastUpdatedAt: string;
  closedAt: string | null;
  transactionId: string;
  merchantName: string;
  transactionDate: string;
}

export interface DisputeHistoryEntry {
  id: string;
  fromStatus: DisputeStatus | null;
  toStatus: DisputeStatus;
  actor: DisputeActor;
  note: string;
  occurredAt: string;
}

export interface DisputedTransaction {
  id: string;
  reference: string;
  merchantName: string;
  description: string;
  category: TransactionCategory;
  channel: TransactionChannel;
  transactionDate: string;
  accountName: string;
  cardLast4: string | null;
}

export interface DisputeDetails {
  id: string;
  reference: string;
  status: DisputeStatus;
  reason: DisputeReason;
  reasonLabel: string;
  description: string;
  amount: number;
  currency: string;
  submittedAt: string;
  lastUpdatedAt: string;
  closedAt: string | null;
  resolutionNote: string | null;
  refundTransactionId: string | null;
  canWithdraw: boolean;
  transaction: DisputedTransaction;
  history: DisputeHistoryEntry[];
}

export interface DisputeSummary {
  open: number;
  resolved: number;
  rejected: number;
  withdrawn: number;
  total: number;
  totalRefunded: number;
  currency: string;
}

export interface CreateDisputeRequest {
  transactionId: string;
  reason: DisputeReason;
  description: string;
}

export interface AppNotification {
  id: string;
  title: string;
  message: string;
  disputeId: string | null;
  createdAt: string;
  isRead: boolean;
  deliveryStatus: NotificationDeliveryStatus;
  deliveredAt: string | null;
}

export interface NotificationFeed {
  items: AppNotification[];
  unreadCount: number;
}
