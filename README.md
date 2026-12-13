# Distributed API rate limiter

## Start and stop

With Docker running:

```
docker compose up
```

The first start takes longer, because it builds the images. Then call the API at `http://localhost:8080/api/ping` from a second terminal. To stop it, press `Ctrl+C`, then:

```
docker compose down
```

## API keys

Send the key in the `X-Api-Key` header.

| Plan | Limit per second | Keys |
|---|---|---|
| Free | 10 | `free-key-1`, `free-key-2`, `free-key-3` |
| Pro | 100 | `pro-key-1`, `pro-key-2`, `pro-key-3` |

## Examples

`200`, with `X-RateLimit-Limit` and `X-RateLimit-Remaining`:

PowerShell:

```powershell
curl.exe -i -H "X-Api-Key: free-key-1" http://localhost:8080/api/ping
```

bash:

```bash
curl -i -H "X-Api-Key: free-key-1" http://localhost:8080/api/ping
```

`401`, unknown key:

PowerShell:

```powershell
curl.exe -i -H "X-Api-Key: nope" http://localhost:8080/api/ping
```

bash:

```bash
curl -i -H "X-Api-Key: nope" http://localhost:8080/api/ping
```

`429`: eleven calls with a Free key within one second. The first ten get `200`; the eleventh gets `429`, with `Retry-After`. Wait a second after the previous example, because it uses the same key.

PowerShell:

```powershell
curl.exe -i -H "X-Api-Key: free-key-1" "http://localhost:8080/api/ping?n=[1-11]"
```

bash:

```bash
curl -i -H "X-Api-Key: free-key-1" "http://localhost:8080/api/ping?n=[1-11]"
```

## Tests

With the system running and Node installed: `npm --prefix tests cit`

## How it works

HAProxy, the load balancer, spreads the requests over three identical instances of the API. All instances share one Redis, an in-memory store, which keeps, for each key, the time of every request let through in the last second, so the limit holds over any rolling second and not only within the seconds of the clock. Each check runs in Redis as a single script that nothing else can interrupt, so simultaneous requests cannot slip past the limit, whichever instances receive them.

## Assumptions and decisions

The task leaves some cases open. This is how the service handles them. Redis holds the request counts for all instances.

**When something fails**

- **Redis loses its state:** every key starts with a full new limit. The counts are kept only in memory, so a restart of Redis normally causes this. A key can get up to double its limit within one second around the loss; this is a deliberate exception to the rule that no extra requests slip through, because, once Redis is back, clients should not be held up by a failure on our side.
- **Redis cannot be reached:** a valid key gets `503` and no request is let through, because the limit cannot be checked. Normal answers return by themselves once Redis is back.
- **After Redis hangs or the connection to it breaks:** a request answered with `503` may still have been counted, so the key can get a `429` too early for a moment.
- **An instance stops:** some requests may fail for up to 5 seconds, and errors from the load balancer itself have no rate-limit headers. The limit still holds, because the counts are in Redis and not in the instance.
- **The computer's clock is corrected:** a key may get new requests a moment too early, or be refused for up to one second too long. This is rare, and we accept it rather than replace Redis with a counter of our own.

**How requests are counted**

- **The second:** a request counts for one second from the moment the service lets it through, not from the moment the client sent it.
- **Rejected requests:** a request answered with `429` does not use up the limit, so a client that keeps retrying does not block itself.
- **`Retry-After`:** it is in whole seconds, so it is always `1`, which can be up to almost a second longer than needed. A retry after that time succeeds unless another request with the same key takes the free place first.

**What is limited**

- **Only `GET /api/ping`:** the limit and its headers apply to this endpoint alone. Wrong paths get `404` and wrong methods `405`, without rate-limit headers and without using up the limit.
- **Missing or unknown keys:** they get `401` without rate-limit headers and are never limited, because they have no plan. Keys must match exactly, including upper and lower case, and a request with several `X-Api-Key` headers counts as having an unknown key.
