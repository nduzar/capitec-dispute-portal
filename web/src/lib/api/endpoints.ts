import { request } from './client';
import type {
  Account,
  CreateDisputeRequest,
  CustomerProfile,
  DisputeDetails,
  DisputeListItem,
  DisputeQuery,
  DisputeReasonOption,
  DisputeSummary,
  NotificationFeed,
  PagedResult,
  Transaction,
  TransactionQuery,
} from './types';

export const api = {
  auth: {
    login: (credentials: { email: string; password: string }) =>
      request<CustomerProfile>('/auth/login', { method: 'POST', body: credentials }),
    logout: () => request<void>('/auth/logout', { method: 'POST' }),
    me: () => request<CustomerProfile>('/auth/me'),
  },
  accounts: {
    list: () => request<Account[]>('/accounts'),
  },
  transactions: {
    list: (query: TransactionQuery) => request<PagedResult<Transaction>>('/transactions', { query }),
    get: (id: string) => request<Transaction>(`/transactions/${encodeURIComponent(id)}`),
  },
  disputes: {
    list: (query: DisputeQuery) => request<PagedResult<DisputeListItem>>('/disputes', { query }),
    get: (id: string) => request<DisputeDetails>(`/disputes/${encodeURIComponent(id)}`),
    summary: () => request<DisputeSummary>('/disputes/summary'),
    reasons: () => request<DisputeReasonOption[]>('/disputes/reasons'),
    create: (body: CreateDisputeRequest) => request<DisputeDetails>('/disputes', { method: 'POST', body }),
    withdraw: (id: string, reason?: string) =>
      request<DisputeDetails>(`/disputes/${encodeURIComponent(id)}/withdraw`, {
        method: 'POST',
        body: { reason: reason?.trim() || null },
      }),
  },
  notifications: {
    feed: () => request<NotificationFeed>('/notifications'),
    markRead: (id: string) =>
      request<void>(`/notifications/${encodeURIComponent(id)}/read`, { method: 'POST' }),
    markAllRead: () => request<void>('/notifications/read-all', { method: 'POST' }),
  },
};
