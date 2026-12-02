import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { problem, profile } from '../../test/fixtures';
import { renderRoute } from '../../test/render';
import { api, http, HttpResponse, server } from '../../test/server';
import { LoginPage } from './LoginPage';
import { RequireAuth } from './RequireAuth';

const signedOut = () =>
  server.use(
    http.get(api('/auth/me'), () => HttpResponse.json(problem(401, 'Unauthorized'), { status: 401 })),
  );

describe('LoginPage', () => {
  it('validates the form before calling the API', async () => {
    signedOut();
    const { user } = renderRoute(<LoginPage />, { path: '/login' });

    await user.click(await screen.findByRole('button', { name: 'Sign in' }));

    expect(await screen.findByText('Enter your e-mail address')).toBeInTheDocument();
    expect(screen.getByText('Enter your password')).toBeInTheDocument();
    expect(screen.getByLabelText('E-mail address')).toHaveAttribute('aria-invalid', 'true');
  });

  it('shows a generic error for wrong credentials', async () => {
    signedOut();
    server.use(
      http.post(api('/auth/login'), () =>
        HttpResponse.json(
          problem(401, 'The e-mail address or password is incorrect.', 'auth.invalid_credentials'),
          { status: 401 },
        ),
      ),
    );
    const { user } = renderRoute(<LoginPage />, { path: '/login' });

    await user.type(await screen.findByLabelText('E-mail address'), 'thandi.mokoena@example.com');
    await user.type(screen.getByLabelText('Password'), 'wrong');
    await user.click(screen.getByRole('button', { name: 'Sign in' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'The e-mail address or password is incorrect.',
    );
  });

  it('signs in with a demo account and returns to the requested page', async () => {
    signedOut();
    let submitted: unknown;
    server.use(
      http.post(api('/auth/login'), async ({ request }) => {
        submitted = await request.json();
        return HttpResponse.json(profile);
      }),
    );
    const { user } = renderRoute(<LoginPage />, {
      path: '/login',
      url: '/login?returnTo=%2Fdisputes%3Fview%3Dhistory',
    });

    await user.click(await screen.findByRole('button', { name: /Thandi Mokoena/ }));
    await user.click(screen.getByRole('button', { name: 'Sign in' }));

    expect(await screen.findByTestId('location')).toHaveTextContent('/disputes?view=history');
    expect(submitted).toEqual({ email: 'thandi.mokoena@example.com', password: 'Passw0rd!' });
  });

  it('refuses to redirect to another site after sign-in', async () => {
    signedOut();
    server.use(http.post(api('/auth/login'), () => HttpResponse.json(profile)));
    const { user } = renderRoute(<LoginPage />, {
      path: '/login',
      url: '/login?returnTo=%2F%2Fevil.example.com',
      routes: [{ path: '/', element: <p>Home</p> }],
    });

    await user.click(await screen.findByRole('button', { name: /Ayesha Patel/ }));
    await user.click(screen.getByRole('button', { name: 'Sign in' }));

    expect(await screen.findByText('Home')).toBeInTheDocument();
  });
});

describe('RequireAuth', () => {
  it('sends signed-out visitors to sign in, remembering where they were going', async () => {
    signedOut();

    renderRoute(
      <RequireAuth>
        <p>Secret</p>
      </RequireAuth>,
      { path: '/disputes', url: '/disputes' },
    );

    expect(await screen.findByTestId('location')).toHaveTextContent('/login?returnTo=%2Fdisputes');
    expect(screen.queryByText('Secret')).not.toBeInTheDocument();
  });

  it('renders protected content for a signed-in customer', async () => {
    renderRoute(
      <RequireAuth>
        <p>Secret</p>
      </RequireAuth>,
    );

    expect(await screen.findByText('Secret')).toBeInTheDocument();
  });
});
