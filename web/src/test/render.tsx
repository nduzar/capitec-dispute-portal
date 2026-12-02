import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ReactElement } from 'react';
import { createMemoryRouter, RouterProvider, useLocation, type RouteObject } from 'react-router';

function LocationProbe() {
  const location = useLocation();
  return <div data-testid="location">{`${location.pathname}${location.search}`}</div>;
}

interface RenderRouteOptions {
  /** Route pattern the component under test is mounted at, e.g. "/disputes/:disputeId". */
  path?: string;
  /** Initial URL, e.g. "/disputes/dsp-1". */
  url?: string;
  /** Extra routes the test may navigate to. */
  routes?: RouteObject[];
}

/**
 * Renders a page inside a real (in-memory) router and a fresh query client, so tests exercise routing,
 * URL state and data fetching exactly as the app does. Unknown destinations render a location probe.
 */
export function renderRoute(
  ui: ReactElement,
  { path = '/', url = path, routes = [] }: RenderRouteOptions = {},
) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false, refetchOnWindowFocus: false }, mutations: { retry: false } },
  });

  const router = createMemoryRouter(
    [{ path, element: ui }, ...routes, { path: '*', element: <LocationProbe /> }],
    {
      initialEntries: [url],
    },
  );

  const user = userEvent.setup();
  const utils = render(
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  );

  return { ...utils, user, router, queryClient };
}
