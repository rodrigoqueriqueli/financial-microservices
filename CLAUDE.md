# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build & Run Commands

```powershell
# Build entire solution
dotnet build FinancialSystem.sln

# Build a specific service
dotnet build src/AccountService/AccountService.csproj

# Start the full stack (services + infrastructure)
docker-compose up --build

# Start with separate monitoring stack
docker-compose -f docker-compose.monitoring.yml up

# Apply EF Core migrations for a specific service (from the service directory)
dotnet ef database update --project src/AccountService/AccountService.csproj
```

## Architecture

Three ASP.NET Core 10 microservices communicate asynchronously via RabbitMQ. Each service owns its own PostgreSQL database (database-per-service pattern).

**Event flow:**
```
POST /accounts/{id}/debit
  → AccountService publishes AccountDebitedEvent
    → TransactionService consumes it, publishes TransactionCreatedEvent
      → PaymentService consumes it, publishes PaymentProcessedEvent
```

**Shared event contracts** are in `src/Contracts/Events/` and referenced by all services.

## Key Design Patterns

- **Inbox pattern (idempotency):** Each consumer writes to a `ProcessedMessages` table before processing. Duplicate messages are silently skipped.
- **Dead-letter queues:** Messages that exhaust all retries land in a DLQ (`<queue>.dlq`) for manual inspection.
- **Retry policy:** Two phases — immediate retries (default 2), then exponential backoff retries (default 4, base 1s). Controlled via env vars: `RABBITMQ_IMMEDIATE_RETRIES`, `RABBITMQ_BACKOFF_RETRIES`, `RABBITMQ_BACKOFF_BASE_SECONDS`.
- **Fault tolerance toggle:** `FEATURE_RABBITMQ_TOLERANCE=true` enables retry/DLQ behavior; `false` disables it (fail-fast mode for experiments).
- **Minimal APIs:** No controllers — endpoints are registered directly in `Program.cs`.

## Infrastructure Ports

| Service | HTTP |
|---|---|
| AccountService | 8080 |
| TransactionService | 8081 |
| PaymentService | 8082 |
| RabbitMQ management | 15672 |
| PostgreSQL (account) | 5433 |
| PostgreSQL (transaction) | 5434 |
| PostgreSQL (payment) | 5435 |
| Prometheus | 9090 |
| Grafana | 3000 (admin/admin) |

## Observability

Every service exposes `/metrics` (Prometheus format) on its HTTP port. Prometheus scrapes every 5 seconds. A pre-built Grafana dashboard is provisioned at startup from `monitoring/grafana/dashboards/`.

To mark chaos experiment boundaries in metrics:
```
POST /metrics/chaos/start
POST /metrics/chaos/end
```

## Chaos Engineering Scripts

PowerShell scripts in `scripts/chaos/` inject failures into the running stack:

```powershell
# Stop a service container for N seconds
.\scripts\chaos\Inject-ConsumerOutage.ps1 -ContainerName transaction-service -DurationSeconds 60 -Mode stop

# Run a combined load + fault experiment
.\scripts\experiments\Run-Experiment.ps1

# Generate load (configure TPS and duration inside the script)
.\scripts\load\LoadGenerator.ps1
```

## Network Isolation

Docker Compose uses isolated networks per service: `account-db-net`, `transaction-db-net`, `payment-db-net`, `broker-net`, `observability-net`. Services can only reach their own database and the shared broker network.
