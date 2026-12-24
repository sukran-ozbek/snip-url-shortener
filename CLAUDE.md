# Snip

## Goal
A small, production-quality portfolio project built in one day: a URL shortener whose main
purpose is to show Redis caching, rate limiting and a custom middleware.
Scope is fixed; anything in "Out of scope" must not be built.

## Stack
- ASP.NET Core 8 Minimal API, EF Core 8, PostgreSQL 16 (Npgsql)
- Redis 7 with StackExchange.Redis (cache-aside, INCR click counter)
- Built-in ASP.NET Core rate limiter, ProblemDetails for errors, Swagger
- xUnit + FluentAssertions (unit), WebApplicationFactory + Testcontainers (integration)
- GitHub Actions, Docker Compose

## Conventions
- Code, comments, commit messages and README in English.
- Small, focused commits using Conventional Commits (feat:, fix:, test:, docs:, ci:, chore:).
- No secrets in the repo. The credentials in docker-compose.yml are for local use only.
- Prefer clarity over cleverness; explain non-obvious decisions in short comments.
- Redis is optional at runtime: every Redis call must fall back to PostgreSQL, never throw to the client.
- Cache TTL must never outlive the link's expiry.

## Workflow rules
- Before writing code for a step, state the plan in 3-5 bullets.
- After each step: build, run tests, fix failures, then summarise what changed.
- Never disable or skip a failing test to make the build green.
- Ask before adding a new package.

## Commands
- Build: `dotnet build`
- Test: `dotnet test` (integration tests need Docker running)
- Run: `docker compose up --build` → http://localhost:8080/swagger
- Run locally: `docker compose up -d db redis` then `dotnet run --project src/Snip.Api`
- Benchmark: `CREATE_LINK_LIMIT_PER_MINUTE=1000 docker compose up -d --build` then `python3 scripts/benchmark.py`
- New migration: `dotnet tool run dotnet-ef migrations add <Name> -p src/Snip.Api -s src/Snip.Api -o Data/Migrations`

## Out of scope
- User accounts
- Custom domains and custom aliases
- Analytics dashboard
