# Snip

[![CI](https://github.com/sukran-ozbek/snip-url-shortener/actions/workflows/ci.yml/badge.svg)](https://github.com/sukran-ozbek/snip-url-shortener/actions/workflows/ci.yml)
![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4)
![Redis](https://img.shields.io/badge/Redis-7-DC382D)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-336791)

**Live demo:** https://snip-url-shortener-demo.vercel.app · **API docs:** https://snip-url-shortener-demo.vercel.app/swagger

The demo page is a small HTML and JavaScript client in `src/Snip.Api/wwwroot`, served by the API itself, so it calls the API from the same origin.

A small URL shortener built with **ASP.NET Core 8 Minimal APIs**, **Redis** and **PostgreSQL**.
It turns a long URL into a short code and redirects visitors, serving hot links straight from Redis.

The interesting part is not the feature set but the engineering around it:
a **cache-aside** strategy whose TTL follows each link's expiry, **click counting with Redis INCR**
flushed to the database in batches, **per-IP rate limiting**, a **custom request-timing middleware**,
and a service that **keeps working when Redis goes down**.

## Features

- Shorten a URL, optionally with an expiry date (expired links answer **410 Gone**)
- **302 redirects** served from Redis on a cache hit, from PostgreSQL on a miss
- **Click counter** per link, counted in Redis and flushed to PostgreSQL by a background service
- **Rate limiting**: 10 new links per minute per IP with the built-in ASP.NET Core rate limiter
- **Custom middleware** logging method, path, status, duration and cache result for every request,
  plus a standard `Server-Timing` header
- `X-Cache: HIT | MISS | BYPASS` header on every redirect
- **Graceful degradation**: if Redis is unavailable, redirects and clicks fall back to PostgreSQL
  and `/health` reports `Degraded` instead of failing
- RFC 7807 `ProblemDetails` for every error, Swagger UI, one-command start with Docker Compose

## How a redirect works

```mermaid
flowchart LR
    C[Client] -->|GET /aZ3kP9q| M[RequestTimingMiddleware]
    M --> E[Redirect endpoint]
    E -->|1. GET snip:link:code| R[(Redis)]
    R -->|hit| E
    E -->|2. on miss: SELECT| P[(PostgreSQL)]
    P --> E
    E -->|3. SET with TTL = time to expiry| R
    E -->|4. INCR click counter| R
    E -->|302 Location| C
    F[ClickFlushService] -->|every 10 s: move counts| P
    R -.->|pending counts| F
```

1. Look up the code in Redis. A **hit** redirects without touching the database.
2. On a **miss**, read PostgreSQL (404 if unknown, 410 if expired).
3. Write the URL back to Redis. The TTL is the time left until the link expires, capped at 24 hours,
   so a cached entry can never outlive its link.
4. Count the click with `INCR` and add the code to a "pending" set. `ClickFlushService` moves
   the counts to PostgreSQL in one `UPDATE ... SET clicks = clicks + n` per link.

## Cache hit vs miss

Measured with [`scripts/benchmark.py`](scripts/benchmark.py): 1,000 links, each followed twice
(first request a miss, second a hit), everything running in Docker Compose on one machine.
"Server" is the time inside the API from the `Server-Timing` header; "round trip" is measured by the client.

| Cache | Server avg | Server p50 | Server p95 | Round trip avg | Round trip p95 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Miss (PostgreSQL) | 1.63 ms | 1.52 ms | 2.49 ms | 2.05 ms | 2.97 ms |
| Hit (Redis) | 0.61 ms | 0.52 ms | 1.18 ms | 1.03 ms | 1.73 ms |

A cache hit is about **2.7x faster** inside the API. Both paths include the Redis `INCR` for the click.
The gap grows with a bigger table, a remote database or a busier server; locally the database is
already small and close. Numbers vary by machine, so run it yourself:

```bash
CREATE_LINK_LIMIT_PER_MINUTE=1000 docker compose up -d --build
python3 scripts/benchmark.py --links 1000
```

## API

| Method | Route | Description |
| --- | --- | --- |
| POST | `/links` | Shorten a URL. Body: `{ "url": "...", "expiresAt": "2027-01-31T00:00:00Z" }` (expiry optional). Rate limited. |
| GET | `/{code}` | Redirect (302) to the original URL. 404 if unknown, 410 if expired. |
| GET | `/links/{code}` | The link with its click count |
| GET | `/health` | `Healthy`, or `Degraded` when Redis is down |

### Examples

```bash
# Shorten
curl -s -X POST http://localhost:8080/links \
  -H "Content-Type: application/json" \
  -d '{"url":"https://learn.microsoft.com/aspnet/core/performance/rate-limit","expiresAt":"2027-01-31T00:00:00Z"}'
# {"code":"H8mAM3T","shortUrl":"http://localhost:8080/H8mAM3T","url":"https://learn.microsoft.com/...","createdAt":"...","expiresAt":"2027-01-31T00:00:00+00:00"}

# Follow it (first time a MISS, then a HIT)
curl -si http://localhost:8080/H8mAM3T | grep -iE "HTTP/|location|x-cache|server-timing"
# HTTP/1.1 302 Found
# Location: https://learn.microsoft.com/aspnet/core/performance/rate-limit
# X-Cache: HIT
# Server-Timing: app;dur=0.58

# Stats
curl -s http://localhost:8080/links/H8mAM3T
# {"code":"H8mAM3T","url":"...","clicks":2,"createdAt":"...","expiresAt":"...","expired":false}

# The 11th link in a minute is rejected
# HTTP/1.1 429 Too Many Requests
# Retry-After: 60
```

Request log written by the middleware:

```
info: Snip.Api.Middleware.RequestTimingMiddleware[0]
      GET /H8mAM3T responded 302 in 0.58 ms (cache: HIT)
```

## Design decisions

| Decision | Why |
| --- | --- |
| Random 7-character Base62 codes instead of a Base62-encoded database ID | Codes can't be enumerated and don't reveal how many links exist. 62⁷ ≈ 3.5 trillion combinations; a unique index catches the rare collision and the service retries with a new code. |
| Cache-aside instead of write-through | Only links that are actually visited take up Redis memory. Creating a link never depends on Redis. |
| Cache TTL = time left until expiry (max 24 h) | Expired links disappear from Redis on their own, so a hit is always a live link. |
| Clicks counted with `INCR`, flushed in batches | A popular link doesn't turn every redirect into a database write. |
| Redis failures are caught and fall back to PostgreSQL | Redis is an optimisation, not a dependency. The connection fails fast (`BacklogPolicy.FailFast`) so an outage doesn't add seconds to each request. |
| `/health` reports **Degraded**, not Unhealthy, without Redis | The instance still serves traffic; a load balancer shouldn't remove it. |
| 302 instead of 301 | Browsers cache permanent redirects and would skip the click counter. |
| In-memory fixed-window rate limiter | Enough for one instance. Several instances would need a shared limiter in Redis (out of scope). |
| Integration tests use real PostgreSQL and Redis containers | Tests run the same SQL, migrations and Redis commands as production, including a Redis outage. |

## Project structure

```
src/Snip.Api
  Links/          Entity, code generator, validation, service (cache-aside flow), endpoints
  Caching/        Redis link cache, TTL rule, cache status
  Clicks/         Redis click counter, flusher and its background service
  Data/           EF Core DbContext, repository, migrations
  Middleware/     RequestTimingMiddleware
  RateLimiting/   Per-IP limiter for link creation
  Health/         Redis health check
tests/
  Snip.UnitTests         Service and rule tests with in-memory fakes (no database, no Redis)
  Snip.IntegrationTests  Full HTTP tests against PostgreSQL and Redis in Docker (Testcontainers)
scripts/benchmark.py     Cache hit vs miss latency
```

## Running it

**With Docker (one command):**

```bash
docker compose up --build
```

Then open http://localhost:8080/swagger.

**Locally with the .NET SDK:**

```bash
docker compose up -d db redis
dotnet run --project src/Snip.Api   # http://localhost:5080/swagger, migrations run automatically
```

**Tests** (integration tests need Docker running):

```bash
dotnet test
```

**Try the Redis outage yourself:**

```bash
docker compose stop redis
curl -si http://localhost:8080/<code> | grep -i x-cache   # X-Cache: BYPASS, still a 302
curl -s http://localhost:8080/health                       # Degraded
docker compose start redis                                 # reconnects on its own
```

## Configuration

| Setting | Default | Meaning |
| --- | --- | --- |
| `ConnectionStrings:Default` | local PostgreSQL | Database connection |
| `ConnectionStrings:Redis` | `localhost:6379` | Redis connection |
| `Cache:DefaultTtl` | `1.00:00:00` | Max time a link stays cached |
| `Clicks:FlushInterval` | `00:00:10` | How often click counts move to PostgreSQL |
| `RateLimiting:CreateLink:PermitLimit` | `10` | New links per window per IP |
| `RateLimiting:CreateLink:Window` | `00:01:00` | Rate limit window |
| `Snip:PublicBaseUrl` | request host | Base used to build `shortUrl` |

## Deliberately out of scope

- User accounts and per-user links
- Custom domains and custom aliases
- An analytics dashboard (only a total click count is kept)
- A distributed rate limiter for several instances

## License

[MIT](LICENSE)
