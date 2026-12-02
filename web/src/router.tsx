import { createBrowserRouter, type RouteObject } from 'react-router';
import { PageLoader } from './components/ui/Feedback';
import { RequireAuth } from './features/auth/RequireAuth';
import { NotFoundPage, RouteErrorBoundary } from './features/errors/ErrorPages';
import { AppLayout } from './features/layout/AppLayout';

// Pages are code-split per route: the shell loads first and each screen is fetched on demand.
export const routes: RouteObject[] = [
  {
    hydrateFallbackElement: <PageLoader />,
    errorElement: <RouteErrorBoundary />,
    children: [
      {
        path: '/login',
        lazy: () => import('./features/auth/LoginPage').then((m) => ({ Component: m.LoginPage })),
      },
      {
        element: (
          <RequireAuth>
            <AppLayout />
          </RequireAuth>
        ),
        errorElement: <RouteErrorBoundary />,
        children: [
          {
            index: true,
            lazy: () =>
              import('./features/overview/OverviewPage').then((m) => ({ Component: m.OverviewPage })),
          },
          {
            path: 'transactions',
            lazy: () =>
              import('./features/transactions/TransactionsPage').then((m) => ({
                Component: m.TransactionsPage,
              })),
          },
          {
            path: 'transactions/:transactionId/dispute',
            lazy: () =>
              import('./features/disputes/CreateDisputePage').then((m) => ({
                Component: m.CreateDisputePage,
              })),
          },
          {
            path: 'disputes',
            lazy: () =>
              import('./features/disputes/DisputesPage').then((m) => ({ Component: m.DisputesPage })),
          },
          {
            path: 'disputes/:disputeId',
            lazy: () =>
              import('./features/disputes/DisputeDetailPage').then((m) => ({
                Component: m.DisputeDetailPage,
              })),
          },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
];

export const createAppRouter = () => createBrowserRouter(routes);
