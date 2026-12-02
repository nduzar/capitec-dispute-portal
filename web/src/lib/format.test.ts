import { describe, expect, it } from 'vitest';
import { formatDate, formatMoney, formatRelative, humanise, localDayToIso } from './format';

const NBSP = ' ';

describe('formatMoney', () => {
  it.each([
    [1249, `R${NBSP}1${NBSP}249.00`],
    [0.5, `R${NBSP}0.50`],
    [1234567.891, `R${NBSP}1${NBSP}234${NBSP}567.89`],
    [999, `R${NBSP}999.00`],
  ])('formats %d as %s', (amount, expected) => {
    expect(formatMoney(amount)).toBe(expected);
  });

  it('prefixes debits and credits explicitly', () => {
    expect(formatMoney(1249.5, { sign: 'debit' })).toBe(`−R${NBSP}1${NBSP}249.50`);
    expect(formatMoney(32500, { sign: 'credit' })).toBe(`+R${NBSP}32${NBSP}500.00`);
  });

  it('shows a minus for negative balances', () => {
    expect(formatMoney(-20)).toBe(`−R${NBSP}20.00`);
  });
});

describe('dates', () => {
  it('formats dates for South African readers', () => {
    expect(formatDate('2026-11-14T12:02:00Z')).toBe('14 Nov 2026');
  });

  it('describes recent times relatively', () => {
    const now = new Date('2026-12-02T12:00:00Z');
    expect(formatRelative('2026-12-02T11:59:40Z', now)).toBe('just now');
    expect(formatRelative('2026-12-02T11:55:00Z', now)).toBe('5 minutes ago');
    expect(formatRelative('2026-12-01T12:00:00Z', now)).toBe('yesterday');
    expect(formatRelative('2026-11-02T12:00:00Z', now)).toBe('last month');
  });

  it('converts a date input to the full local day', () => {
    expect(localDayToIso('2026-11-14', 'start')).toBe('2026-11-14T00:00:00.000Z');
    expect(localDayToIso('2026-11-14', 'end')).toBe('2026-11-14T23:59:59.999Z');
  });
});

it('humanises enum values', () => {
  expect(humanise('UnderReview')).toBe('Under Review');
  expect(humanise('Groceries')).toBe('Groceries');
});
