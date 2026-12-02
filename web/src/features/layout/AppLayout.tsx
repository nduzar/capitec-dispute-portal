import { LogOut } from 'lucide-react';
import { NavLink, Outlet, useNavigate } from 'react-router';
import { useLogout, useSession } from '../../lib/api/queries';
import { cn } from '../../lib/cn';
import { BrandMark } from './BrandMark';
import { NotificationBell } from './NotificationBell';

const navItems = [
  { to: '/', label: 'Overview', end: true },
  { to: '/transactions', label: 'Transactions', end: false },
  { to: '/disputes', label: 'Disputes', end: false },
];

export function AppLayout() {
  const { data: customer } = useSession();
  const logout = useLogout();
  const navigate = useNavigate();

  const initials = customer ? `${customer.firstName[0] ?? ''}${customer.lastName[0] ?? ''}` : '';

  const signOut = () => logout.mutate(undefined, { onSettled: () => navigate('/login', { replace: true }) });

  return (
    <div className="min-h-dvh bg-slate-50">
      <a
        href="#main"
        className="sr-only z-50 rounded-md bg-white px-3 py-2 text-sm font-medium focus:not-sr-only focus:fixed focus:left-4 focus:top-4"
      >
        Skip to content
      </a>

      <header className="sticky top-0 z-30 border-b border-slate-200/80 bg-white/90 backdrop-blur">
        <div className="mx-auto flex h-16 max-w-6xl items-center gap-6 px-4 sm:px-6">
          <NavLink to="/" aria-label="Dispute Portal home">
            <BrandMark />
          </NavLink>

          <nav aria-label="Main" className="hidden md:block">
            <ul className="flex gap-1">
              {navItems.map((item) => (
                <li key={item.to}>
                  <NavLink to={item.to} end={item.end} className={navClass}>
                    {item.label}
                  </NavLink>
                </li>
              ))}
            </ul>
          </nav>

          <div className="ml-auto flex items-center gap-2">
            <NotificationBell />
            <div className="hidden items-center gap-2.5 border-l border-slate-200 pl-3 sm:flex">
              <span
                aria-hidden
                className="grid size-8 place-items-center rounded-full bg-brand-100 text-xs font-semibold text-brand-800"
              >
                {initials}
              </span>
              <span className="text-sm font-medium text-slate-700">{customer?.firstName}</span>
            </div>
            <button
              type="button"
              onClick={signOut}
              className="rounded-full p-2 text-slate-500 hover:bg-slate-100 hover:text-slate-900"
            >
              <LogOut aria-hidden className="size-5" />
              <span className="sr-only">Sign out</span>
            </button>
          </div>
        </div>

        <nav aria-label="Main mobile" className="border-t border-slate-100 md:hidden">
          <ul className="mx-auto flex max-w-6xl gap-1 overflow-x-auto px-4 py-2">
            {navItems.map((item) => (
              <li key={item.to}>
                <NavLink to={item.to} end={item.end} className={navClass}>
                  {item.label}
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>
      </header>

      <main id="main" className="mx-auto max-w-6xl px-4 py-8 sm:px-6">
        <Outlet />
      </main>

      <footer className="mx-auto max-w-6xl px-4 pb-10 text-xs text-slate-400 sm:px-6">
        Demo environment. All customers, accounts and transactions are fictitious; e-mails are simulated.
      </footer>
    </div>
  );
}

function navClass({ isActive }: { isActive: boolean }) {
  return cn(
    'block whitespace-nowrap rounded-lg px-3 py-2 text-sm font-medium transition-colors',
    isActive ? 'bg-brand-50 text-brand-700' : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900',
  );
}
