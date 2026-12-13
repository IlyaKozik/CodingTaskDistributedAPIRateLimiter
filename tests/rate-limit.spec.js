const { test, expect } = require('@playwright/test');

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const get = (request, key) => request.get('/api/ping', { headers: { 'X-Api-Key': key } });

// Each test starts with its key unused for more than 1 s, so a rerun does not meet earlier budget.
test('simultaneous requests: exactly 100 of 300 are admitted', async ({ request }) => {
  await sleep(1100);
  const started = Date.now();
  const responses = await Promise.all(Array.from({ length: 300 }, () => get(request, 'pro-key-3')));
  const took = Date.now() - started;

  expect(took, `batch took ${took} ms (over 1 s), so more than 100 may rightly be admitted: rerun`).toBeLessThanOrEqual(1000);
  expect(responses.filter((r) => r.status() === 200)).toHaveLength(100);
  expect(responses.filter((r) => r.status() === 429)).toHaveLength(200);
});

test('retry: a request after Retry-After succeeds', async ({ request }) => {
  await sleep(1100);
  const responses = await Promise.all(Array.from({ length: 11 }, () => get(request, 'free-key-3')));
  const refused = responses.filter((r) => r.status() === 429);
  expect(refused).toHaveLength(1);

  const retryAfter = refused[0].headers()['retry-after'];
  expect(retryAfter, 'Retry-After header').toMatch(/^\d+$/);
  await sleep(Number(retryAfter) * 1000);
  expect((await get(request, 'free-key-3')).status()).toBe(200);
});
