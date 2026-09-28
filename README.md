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
# 1. Start infrastructure
docker compose up -d

# 2. Run the API
cd src/TicketExchange.Api && dotnet run

# 3. Run the Worker
cd src/TicketExchange.Worker && dotnet run

# 4. Start the Dashboard
cd src/dashboard && npm install && npm run dev

# 5. Run load test
k6 run tests/load/spike_test.js
```

## Project Structure

```
high-throughput-ticket-exchange/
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
