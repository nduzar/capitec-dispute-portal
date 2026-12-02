const NBSP = ' ';

/**
 * Formats Rand amounts the way South African banking apps display them: "R 1 249.00".
 * Non-breaking spaces keep an amount on one line.
 */
export function formatMoney(amount: number, options: { sign?: 'debit' | 'credit' } = {}): string {
  const [whole = '0', cents = '00'] = Math.abs(amount).toFixed(2).split('.');
  const grouped = whole.replace(/\B(?=(\d{3})+(?!\d))/g, NBSP);
  const prefix = options.sign === 'debit' ? '−' : options.sign === 'credit' ? '+' : amount < 0 ? '−' : '';
  return `${prefix}R${NBSP}${grouped}.${cents}`;
}

const dateFormatter = new Intl.DateTimeFormat('en-ZA', { day: 'numeric', month: 'short', year: 'numeric' });
const timeFormatter = new Intl.DateTimeFormat('en-ZA', { hour: '2-digit', minute: '2-digit', hour12: false });

export const formatDate = (iso: string) => dateFormatter.format(new Date(iso));

export const formatTime = (iso: string) => timeFormatter.format(new Date(iso));

export const formatDateTime = (iso: string) => `${formatDate(iso)}, ${formatTime(iso)}`;

const relativeFormatter = new Intl.RelativeTimeFormat('en', { numeric: 'auto' });
const RELATIVE_UNITS: [Intl.RelativeTimeFormatUnit, number][] = [
  ['year', 365 * 24 * 3600],
  ['month', 30 * 24 * 3600],
  ['week', 7 * 24 * 3600],
  ['day', 24 * 3600],
  ['hour', 3600],
  ['minute', 60],
];

export function formatRelative(iso: string, now: Date = new Date()): string {
  const seconds = Math.round((new Date(iso).getTime() - now.getTime()) / 1000);
  if (Math.abs(seconds) < 45) return 'just now';
  for (const [unit, size] of RELATIVE_UNITS) {
    if (Math.abs(seconds) >= size || unit === 'minute') {
      return relativeFormatter.format(Math.round(seconds / size), unit);
    }
  }
  return 'just now';
}

/** Converts a yyyy-mm-dd value from a date input to the start (or end) of that local day as ISO-8601. */
export function localDayToIso(day: string, edge: 'start' | 'end'): string {
  const [year, month, date] = day.split('-').map(Number);
  const local =
    edge === 'start'
      ? new Date(year ?? 1970, (month ?? 1) - 1, date ?? 1, 0, 0, 0, 0)
      : new Date(year ?? 1970, (month ?? 1) - 1, date ?? 1, 23, 59, 59, 999);
  return local.toISOString();
}

export const humanise = (value: string) => value.replace(/([a-z])([A-Z])/g, '$1 $2');
