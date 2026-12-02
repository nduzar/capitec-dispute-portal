import type { ReactNode } from 'react';
import { Navigate, useLocation } from 'react-router';
import { ErrorState, PageLoader } from '../../components/ui/Feedback';
import { useSession } from '../../lib/api/queries';

/** Route guard: renders children only for a signed-in customer, otherwise redirects to sign in. */
export function RequireAuth({ children }: { children: ReactNode }) {
  const session = useSession();
  const location = useLocation();

  if (session.isPending) {
    return <PageLoader label="Checking your session" />;
  }

  if (session.isError) {
    return (
      <div className="mx-auto max-w-lg p-6">
        <ErrorState error={session.error} onRetry={() => void session.refetch()} />
      </div>
    );
  }

  if (!session.data) {
    const returnTo = `${location.pathname}${location.search}`;
    return <Navigate to={`/login?returnTo=${encodeURIComponent(returnTo)}`} replace />;
  }

  return <>{children}</>;
}
