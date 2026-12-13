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

for (const [key, limit] of [['free-key-2', 10], ['pro-key-2', 100]]) {
  test(`rolling limit with ${key}: never more than ${limit} admitted within 1 s`, async ({ request }) => {
    await sleep(1100);
    const start = performance.now();
    const send = async (round) => {
      const sent = performance.now();
      const response = await get(request, key);
      return { round, status: response.status(), sent, done: performance.now() };
    };
    const calls = [];
    // Uneven rounds of 2.4 s, so that they start at different points of the clock second.
    for (let round = 0; round < 4; round++) {
      for (const [at, count] of [[0, limit / 2], [800, limit / 2], [1200, limit]]) {
        await sleep(Math.max(0, start + round * 2400 + at - performance.now()));
        calls.push(...Array.from({ length: count }, () => send(round)));
      }
    }
    const admitted = (await Promise.all(calls)).filter((c) => c.status === 200);
    expect(new Set(admitted.map((c) => c.round)).size, 'rounds with admitted requests').toBe(4);

    // For each admitted request: time from its send until limit + 1 requests sent from then on were answered.
    const spans = admitted.map((first) => {
      const done = admitted.filter((c) => c.sent >= first.sent).map((c) => c.done).sort((a, b) => a - b);
      return (done[limit] ?? Infinity) - first.sent;
    });
    expect(Math.min(...spans), `shortest span in ms of ${limit + 1} admitted requests`).toBeGreaterThanOrEqual(1000);
  });
}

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
