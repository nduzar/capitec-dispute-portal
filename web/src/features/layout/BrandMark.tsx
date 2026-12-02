import { ShieldCheck } from 'lucide-react';
import { cn } from '../../lib/cn';

export function BrandMark({ inverted = false }: { inverted?: boolean }) {
  return (
    <span className="relative inline-flex items-center gap-2.5">
      <span
        aria-hidden
        className={cn(
          'grid size-9 place-items-center rounded-xl shadow-sm',
          inverted ? 'bg-white text-brand-700' : 'bg-brand-600 text-white',
        )}
      >
        <ShieldCheck className="size-5" />
      </span>
      <span
        className={cn('text-lg font-semibold tracking-tight', inverted ? 'text-white' : 'text-slate-900')}
      >
        Dispute Portal
      </span>
    </span>
  );
}
