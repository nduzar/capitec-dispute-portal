import { Compass, TriangleAlert } from 'lucide-react';
import { isRouteErrorResponse, useRouteError } from 'react-router';
import { LinkButton } from '../../components/ui/Button';
import { EmptyState } from '../../components/ui/Feedback';

export function NotFoundPage() {
  return (
    <div className="flex min-h-[60vh] items-center justify-center">
      <EmptyState
        icon={<Compass className="size-6" />}
        title="We couldn't find that page"
        description="The link may be broken or the page may have moved."
        action={<LinkButton to="/">Go to overview</LinkButton>}
      />
    </div>
  );
}

/** Catches render errors anywhere below a route so one broken view never blanks the whole app. */
export function RouteErrorBoundary() {
  const error = useRouteError();
  if (isRouteErrorResponse(error) && error.status === 404) {
    return <NotFoundPage />;
  }

  return (
    <div className="flex min-h-[60vh] items-center justify-center">
      <EmptyState
        icon={<TriangleAlert className="size-6" />}
        title="Something went wrong"
        description="An unexpected error occurred while showing this page. Please try again."
        action={<LinkButton to="/">Go to overview</LinkButton>}
      />
    </div>
  );
}
