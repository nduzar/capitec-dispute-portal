import { zodResolver } from '@hookform/resolvers/zod';
import { BellRing, History, LockKeyhole, ShieldCheck } from 'lucide-react';
import type { ReactNode } from 'react';
import { useForm } from 'react-hook-form';
import { Navigate, useNavigate, useSearchParams } from 'react-router';
import { z } from 'zod';
import { Button } from '../../components/ui/Button';
import { Alert } from '../../components/ui/Feedback';
import { Field, Input } from '../../components/ui/Form';
import { ApiError } from '../../lib/api/client';
import { useLogin, useSession } from '../../lib/api/queries';
import { BrandMark } from '../layout/BrandMark';

const loginSchema = z.object({
  email: z.string().trim().min(1, 'Enter your e-mail address').email('Enter a valid e-mail address'),
  password: z.string().min(1, 'Enter your password'),
});

type LoginForm = z.infer<typeof loginSchema>;

const DEMO_ACCOUNTS = [
  { name: 'Thandi Mokoena', email: 'thandi.mokoena@example.com', note: 'Has dispute history' },
  { name: 'Johan van der Merwe', email: 'johan.vandermerwe@example.com', note: 'One resolved dispute' },
  { name: 'Ayesha Patel', email: 'ayesha.patel@example.com', note: 'No disputes yet' },
] as const;

const DEMO_PASSWORD = 'Passw0rd!';

/** Only allow same-site relative paths, so the returnTo parameter can't be used as an open redirect. */
function safeReturnTo(value: string | null) {
  return value && value.startsWith('/') && !value.startsWith('//') ? value : '/';
}

export function LoginPage() {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const returnTo = safeReturnTo(searchParams.get('returnTo'));
  const session = useSession();
  const login = useLogin();

  const {
    register,
    handleSubmit,
    setValue,
    formState: { errors },
  } = useForm<LoginForm>({ resolver: zodResolver(loginSchema), defaultValues: { email: '', password: '' } });

  if (session.data) {
    return <Navigate to={returnTo} replace />;
  }

  const onSubmit = handleSubmit((values) =>
    login.mutate(values, { onSuccess: () => navigate(returnTo, { replace: true }) }),
  );

  const fillDemoAccount = (email: string) => {
    setValue('email', email, { shouldValidate: true });
    setValue('password', DEMO_PASSWORD, { shouldValidate: true });
  };

  const loginError =
    login.error instanceof ApiError && login.error.status === 401
      ? 'The e-mail address or password is incorrect.'
      : login.error?.message;

  return (
    <div className="grid min-h-dvh lg:grid-cols-[1.05fr_1fr]">
      <aside className="relative hidden overflow-hidden bg-gradient-to-br from-brand-900 via-brand-800 to-brand-600 p-12 text-white lg:flex lg:flex-col lg:justify-between">
        <div aria-hidden className="absolute -right-24 -top-24 size-96 rounded-full bg-white/5" />
        <div aria-hidden className="absolute -bottom-32 -left-16 size-[28rem] rounded-full bg-white/5" />
        <BrandMark inverted />
        <div className="relative max-w-md space-y-6">
          <h2 className="text-4xl font-semibold leading-tight tracking-tight">
            Spotted something wrong? Dispute it in minutes.
          </h2>
          <ul className="space-y-4 text-brand-100">
            <Feature
              icon={<ShieldCheck className="size-5" />}
              text="Dispute unauthorised, duplicate or incorrect charges"
            />
            <Feature
              icon={<BellRing className="size-5" />}
              text="Get a confirmation and live updates at every step"
            />
            <Feature
              icon={<History className="size-5" />}
              text="See the full history of every dispute you've raised"
            />
          </ul>
        </div>
        <p className="relative text-sm text-brand-200">
          Demo environment — all customers and data are fictitious.
        </p>
      </aside>

      <main className="flex items-center justify-center px-4 py-12 sm:px-8">
        <div className="w-full max-w-sm space-y-8">
          <div className="lg:hidden">
            <BrandMark />
          </div>
          <div>
            <h1 className="text-2xl font-semibold tracking-tight text-slate-900">Sign in</h1>
            <p className="mt-1 text-sm text-slate-500">Use your online banking credentials.</p>
          </div>

          <form onSubmit={onSubmit} noValidate className="space-y-5">
            {loginError && <Alert tone="danger">{loginError}</Alert>}

            <Field label="E-mail address" error={errors.email?.message}>
              {({ id, describedBy, invalid }) => (
                <Input
                  id={id}
                  type="email"
                  autoComplete="username"
                  aria-describedby={describedBy}
                  invalid={invalid}
                  {...register('email')}
                />
              )}
            </Field>

            <Field label="Password" error={errors.password?.message}>
              {({ id, describedBy, invalid }) => (
                <Input
                  id={id}
                  type="password"
                  autoComplete="current-password"
                  aria-describedby={describedBy}
                  invalid={invalid}
                  {...register('password')}
                />
              )}
            </Field>

            <Button
              type="submit"
              size="lg"
              className="w-full"
              loading={login.isPending}
              icon={<LockKeyhole aria-hidden className="size-4" />}
            >
              Sign in
            </Button>
          </form>

          <section
            aria-labelledby="demo-accounts"
            className="rounded-xl border border-dashed border-slate-300 p-4"
          >
            <h2 id="demo-accounts" className="text-sm font-semibold text-slate-700">
              Demo accounts
            </h2>
            <p className="mt-0.5 text-xs text-slate-500">
              Password for all: <code className="rounded bg-slate-100 px-1 py-0.5">{DEMO_PASSWORD}</code>
            </p>
            <ul className="mt-3 space-y-1.5">
              {DEMO_ACCOUNTS.map((account) => (
                <li key={account.email}>
                  <button
                    type="button"
                    onClick={() => fillDemoAccount(account.email)}
                    className="flex w-full items-center justify-between rounded-lg px-3 py-2 text-left text-sm hover:bg-slate-100"
                  >
                    <span className="font-medium text-slate-800">{account.name}</span>
                    <span className="text-xs text-slate-500">{account.note}</span>
                  </button>
                </li>
              ))}
            </ul>
          </section>
        </div>
      </main>
    </div>
  );
}

function Feature({ icon, text }: { icon: ReactNode; text: string }) {
  return (
    <li className="flex items-center gap-3">
      <span aria-hidden className="rounded-lg bg-white/10 p-2 text-white">
        {icon}
      </span>
      {text}
    </li>
  );
}
