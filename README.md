# High-Throughput Ticket Exchange

A distributed concurrency system engineered to handle 100,000+ simultaneous ticket purchase requests with zero double-bookings. Built with C# .NET 8, Redis, PostgreSQL, and a React/TypeScript real-time telemetry dashboard.

## Architecture

```
                    Load Balancer (k6 traffic)
                    |         |         |
               [API-1]   [API-2]   [API-3]
                    \        |        /
                     Redis Stream (XADD)
                    /        |        \
            [Worker-1] [Worker-2] [Worker-3]
                |            |          |
            Redlock      Redlock     Redlock
                \            |          /
              PostgreSQL (FOR UPDATE SKIP LOCKED)
                         |
                    SignalR Hub
                         |
                React Dashboard (WebSocket)
```

## Core Guarantees

- **Zero Double-Bookings**: 10,000 users competing for 5 VIP seats results in exactly 5 successes and 9,995 rejections.
- **Non-Blocking Ingestion**: The API layer never blocks on database locks. It enqueues to Redis and returns 202 Accepted immediately.
- **Three-Layer Safety Net**: Redlock -> SELECT FOR UPDATE SKIP LOCKED -> UNIQUE constraint.
- **Real-Time Telemetry**: Sub-100ms metric updates streamed via SignalR to an industrial dashboard.

## Technology Stack

| Layer | Technology | Purpose |
|-------|-----------|---------|
| Ingestion | C# .NET 8 Minimal API | Accept requests, validate JWT, enqueue to Redis |
| Queue | Redis 7.2 Streams | Durable message queue with consumer groups |
| Locking | Redis Redlock | Distributed mutual exclusion across worker nodes |
| Database | PostgreSQL 16 | Atomic transactions with row-level pessimistic locking |
| Telemetry | SignalR (WebSocket) | Real-time metric broadcast to dashboard |
| Dashboard | React + TypeScript + Vite | Industrial-grade telemetry visualization |
| Load Test | k6 | Simulate 100,000 concurrent users |
| Monitoring | Prometheus + Grafana | Infrastructure-level metrics and alerting |

## Branch Strategy

| Branch | Domain |
|--------|--------|
| `main` | Trunk -- documentation, solution file, merged features |
| `infra/container-cluster` | Docker Compose: PostgreSQL, Redis, Prometheus, Grafana |
| `db/atomic-transactions` | SQL migrations, row-level locking, seed data |
| `api/ingestion-firehose` | C# Minimal API -- zero processing, Redis Stream producer |
| `worker/distributed-lock-engine` | Background service -- Redlock, stream consumer, booking processor |
| `ui/industrial-telemetry` | React dashboard -- live sparklines, metric cards, telemetry table |
| `chore/chaos-engineering` | Intentional race condition + git bisect exercise |

## Quick Start

```bash
# 1. Create your local env file and replace every placeholder
cp .env.example .env
#    e.g. openssl rand -base64 48   (for Jwt__SigningKey and passwords)

# 2. Start infrastructure (Compose reads .env automatically)
docker compose up -d

# 3. Run the API (loads settings from .env into this shell)
cd src/TicketExchange.Api && set -a && . ../../.env && set +a && dotnet run

# 4. Run the Worker (in another shell)
cd src/TicketExchange.Worker && set -a && . ../../.env && set +a && dotnet run

# 5. Start the Dashboard
cd src/dashboard && npm install && npm run dev

# 6. Run load test
k6 run tests/load/spike_test.js
```

## Configuration

No secrets live in the repository. All credentials are supplied at runtime.

**`.env` workflow.** `.env.example` lists every variable with a safe placeholder.
Copy it to `.env` (git-ignored) and fill in real values. Docker Compose reads
`.env` directly and refuses to start if a required variable is missing. The API
and Worker run on the host, so export `.env` into the shell before `dotnet run`
(see Quick Start).

**`dotnet user-secrets` (alternative for local runs).** Both projects have a
`UserSecretsId`; user secrets are loaded in the Development environment
(the default `dotnet run` profile).

```bash
cd src/TicketExchange.Api
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)"

cd ../TicketExchange.Worker
dotnet user-secrets set "ConnectionStrings:Postgres" \
  "Host=localhost;Port=5432;Database=<db>;Username=<user>;Password=<password>;Maximum Pool Size=100"
```

**Required variables**

| Variable | Used by | Notes |
|----------|---------|-------|
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | Compose (postgres) | Applied only when the data volume is first created |
| `GF_SECURITY_ADMIN_USER`, `GF_SECURITY_ADMIN_PASSWORD` | Compose (grafana) | Grafana admin login |
| `ConnectionStrings__Postgres` | Worker | Must match the Postgres values above; Worker fails at startup if missing |
| `Jwt__SigningKey` | API | At least 32 bytes; API fails at startup if missing or too short |
| `Jwt__Issuer`, `Jwt__Audience` | API | Defaults in `appsettings.json`; override if needed |
| `Cors__AllowedOrigins__0`, `__1`, ... | API, Worker | Dashboard origins. Development defaults in `appsettings.Development.json`; required in other environments |
| `Redis__ConnectionString` | API, Worker | Optional, defaults to `localhost:6379` |

> PostgreSQL only reads `POSTGRES_PASSWORD` when it initialises an empty data
> volume. If you already have a `pgdata` volume, either change the password with
> `ALTER USER` or recreate the volume (`docker compose down -v` deletes all data).

## Security

- JWT signing key, issuer and audience come from configuration (`Jwt` section)
  and are validated at startup. The API refuses to start if the key is missing
  or shorter than 32 bytes; error messages never include the value. Tokens are
  validated for issuer, audience, lifetime and signature with a 30 s clock skew.
- No secrets are committed. `.env` and `*.env.local` are git-ignored; only
  `.env.example` with placeholders is tracked. CI uses dummy values.
- CORS origins for the dashboard (API and SignalR hub) come from
  `Cors:AllowedOrigins`; there is no wildcard origin.

### Security note

An earlier version of this repository contained hard-coded development secrets
(JWT signing key and database password). They have been removed and **must be
treated as compromised**. Any deployment must use newly generated values, and
the old values must not be reused anywhere.

## Project Structure

```
high-throughput-ticket-exchange/
  .env.example              # Template for local secrets (copy to .env)
  .github/workflows/ci.yml  # CI: .NET build and dashboard build
  docker-compose.yml
  TicketExchange.sln
  infra/                    # Prometheus, Grafana configs
  db/                       # SQL migrations and seed data
  src/
    TicketExchange.Api/     # Ingestion layer
    TicketExchange.Worker/  # Processing layer
    TicketExchange.Shared/  # Shared constants and models
    dashboard/              # React telemetry UI
  tests/
    load/                   # k6 load test scripts
    test_no_race.sh         # Bisect test script
```
