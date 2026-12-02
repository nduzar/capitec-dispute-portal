import { http, HttpResponse } from 'msw';
import { setupServer } from 'msw/node';
import { accounts, paged, profile, reasons, summary, transaction } from './fixtures';

const api = (path: string) => `*/api/v1${path}`;

/** Happy-path defaults; individual tests override with server.use(...). */
export const handlers = [
  http.get(api('/auth/me'), () => HttpResponse.json(profile)),
  http.get(api('/accounts'), () => HttpResponse.json(accounts)),
  http.get(api('/transactions'), () => HttpResponse.json(paged([transaction()]))),
  http.get(api('/disputes/reasons'), () => HttpResponse.json(reasons)),
  http.get(api('/disputes/summary'), () => HttpResponse.json(summary)),
  http.get(api('/disputes'), () => HttpResponse.json(paged([]))),
  http.get(api('/notifications'), () => HttpResponse.json({ items: [], unreadCount: 0 })),
];

export const server = setupServer(...handlers);

export { api, http, HttpResponse };
