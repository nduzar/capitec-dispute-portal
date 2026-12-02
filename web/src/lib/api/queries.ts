import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { ApiError } from './client';
import { api } from './endpoints';
import type { CustomerProfile, DisputeQuery, DisputeStatus, TransactionQuery } from './types';

export const queryKeys = {
  session: ['session'] as const,
  accounts: ['accounts'] as const,
  transactions: (query: TransactionQuery) => ['transactions', query] as const,
  transaction: (id: string) => ['transactions', 'detail', id] as const,
  disputes: (query: DisputeQuery) => ['disputes', 'list', query] as const,
  dispute: (id: string) => ['disputes', 'detail', id] as const,
  disputeSummary: ['disputes', 'summary'] as const,
  disputeReasons: ['dispute-reasons'] as const,
  notifications: ['notifications'] as const,
};

export const isOpenDispute = (status: DisputeStatus) => status === 'Submitted' || status === 'UnderReview';

/** The signed-in customer, or `null` when there is no valid session. */
export function useSession() {
  return useQuery({
    queryKey: queryKeys.session,
    queryFn: async (): Promise<CustomerProfile | null> => {
      try {
        return await api.auth.me();
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) return null;
        throw error;
      }
    },
    staleTime: 5 * 60_000,
  });
}

export function useLogin() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: api.auth.login,
    onSuccess: (profile) => {
      queryClient.clear();
      queryClient.setQueryData(queryKeys.session, profile);
    },
  });
}

export function useLogout() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: api.auth.logout,
    onSettled: () => {
      queryClient.clear();
      queryClient.setQueryData(queryKeys.session, null);
    },
  });
}

export const useAccounts = () => useQuery({ queryKey: queryKeys.accounts, queryFn: api.accounts.list });

export const useTransactions = (query: TransactionQuery) =>
  useQuery({
    queryKey: queryKeys.transactions(query),
    queryFn: () => api.transactions.list(query),
    placeholderData: keepPreviousData,
  });

export const useTransaction = (id: string) =>
  useQuery({ queryKey: queryKeys.transaction(id), queryFn: () => api.transactions.get(id) });

export const useDisputes = (query: DisputeQuery) =>
  useQuery({
    queryKey: queryKeys.disputes(query),
    queryFn: () => api.disputes.list(query),
    placeholderData: keepPreviousData,
  });

/** Polls while the dispute is open so back-office progress appears without a manual refresh. */
export const useDispute = (id: string) =>
  useQuery({
    queryKey: queryKeys.dispute(id),
    queryFn: () => api.disputes.get(id),
    refetchInterval: (query) => (query.state.data && isOpenDispute(query.state.data.status) ? 5_000 : false),
  });

export const useDisputeSummary = () =>
  useQuery({ queryKey: queryKeys.disputeSummary, queryFn: api.disputes.summary });

export const useDisputeReasons = () =>
  useQuery({ queryKey: queryKeys.disputeReasons, queryFn: api.disputes.reasons, staleTime: Infinity });

export const useNotifications = () =>
  useQuery({ queryKey: queryKeys.notifications, queryFn: api.notifications.feed, refetchInterval: 10_000 });

function useInvalidateDisputeData() {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: ['transactions'] }),
      queryClient.invalidateQueries({ queryKey: ['disputes'] }),
      queryClient.invalidateQueries({ queryKey: queryKeys.notifications }),
      queryClient.invalidateQueries({ queryKey: queryKeys.accounts }),
    ]);
}

// Invalidation is deliberately not awaited: awaiting it would refetch the disputed transaction (now
// ineligible) and unmount the form before the caller's onSuccess could navigate to the new dispute.
export function useCreateDispute() {
  const queryClient = useQueryClient();
  const invalidate = useInvalidateDisputeData();
  return useMutation({
    mutationFn: api.disputes.create,
    onSuccess: (dispute) => {
      queryClient.setQueryData(queryKeys.dispute(dispute.id), dispute);
      void invalidate();
    },
  });
}

export function useWithdrawDispute(id: string) {
  const queryClient = useQueryClient();
  const invalidate = useInvalidateDisputeData();
  return useMutation({
    mutationFn: (reason?: string) => api.disputes.withdraw(id, reason),
    onSuccess: (dispute) => {
      queryClient.setQueryData(queryKeys.dispute(dispute.id), dispute);
      void invalidate();
    },
  });
}

export function useMarkNotificationRead() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: api.notifications.markRead,
    onSettled: () => queryClient.invalidateQueries({ queryKey: queryKeys.notifications }),
  });
}

export function useMarkAllNotificationsRead() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: api.notifications.markAllRead,
    onSettled: () => queryClient.invalidateQueries({ queryKey: queryKeys.notifications }),
  });
}
