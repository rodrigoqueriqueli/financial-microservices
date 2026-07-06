# Financial Microservices

A distributed financial system built with .NET 10 microservices, asynchronous event-driven communication via RabbitMQ, and full observability through Prometheus and Grafana. Designed as a study project to explore resilience patterns, chaos engineering, and event-driven architectures in the context of financial operations.

## Objectives

This project serves as a hands-on exploration of:

- **Event-driven architecture** — loosely coupled services communicating through asynchronous domain events
- **Fault tolerance and resilience** — immediate retries, exponential backoff, dead-letter queues, and idempotent message processing
- **Chaos engineering** — controlled fault injection to validate system behavior under failure conditions
- **Observability** — custom Prometheus metrics with pre-built Grafana dashboards for real-time monitoring
- **Database-per-service pattern** — each microservice owns its data store, enforcing bounded contexts

## Architecture

```
┌──────────────┐       HTTP POST /accounts/{id}/debit
│    Client    │ ─────────────────────────────────────────┐
└──────────────┘                                          │
                                                          ▼
┌─────────────────────────────────────────────────────────────────────────┐
│                         DOCKER ENVIRONMENT                              │
│                                                                         │
│  ┌────────────────────┐    ┌──────────────────┐    ┌────────────────┐  │
│  │  Account Service   │    │ Transaction Svc  │    │ Payment Service│  │
│  │    (.NET 10)       │    │    (.NET 10)     │    │   (.NET 10)    │  │
│  │                    │    │                  │    │                │  │
│  │ 1. Debit account   │    │ 3. Create txn    │    │ 5. Create pay  │  │
│  │ 2. Publish event   │    │ 4. Publish event │    │ 6. Publish evt │  │
│  │                    │    │ 7. Update status │    │                │  │
│  └─────────┬──────────┘    └───┬──────▲───────┘    └───┬──────▲────┘  │
│            │                   │      │                 │      │       │
│  ┌─────────▼───────────────────▼──────┴─────────────────▼──────┴────┐  │
│  │                        RabbitMQ (Message Broker)                  │  │
│  │                                                                   │  │
│  │  accounts.exchange ──► transactions.exchange ──► payments.exchange │  │
│  └───────────────────────────────────────────────────────────────────┘  │
│                                                                         │
│  ┌─────────────┐    ┌─────────────┐    ┌─────────────┐                 │
│  │ PostgreSQL  │    │ PostgreSQL  │    │ PostgreSQL  │                 │
│  │ account_db  │    │transaction_db│   │ payment_db  │                 │
│  └─────────────┘    └─────────────┘    └─────────────┘                 │
│                                                                         │
│  ┌─────────────────────────────────────────┐                            │
│  │  Prometheus  ←──── scrape /metrics      │                            │
│  │  Grafana     ←──── query Prometheus     │                            │
│  └─────────────────────────────────────────┘                            │
└─────────────────────────────────────────────────────────────────────────┘
```

### Event Flow

```
HTTP Debit → AccountDebitedEvent → TransactionCreatedEvent → PaymentProcessedEvent → Transaction "Completed"
```

1. Client sends `POST /accounts/{id}/debit`
2. **Account Service** validates balance, debits the account, publishes `AccountDebitedEvent`
3. **Transaction Service** consumes the event, creates a transaction (status: Pending), publishes `TransactionCreatedEvent`
4. **Payment Service** consumes the event, creates a payment (status: Processed), publishes `PaymentProcessedEvent`
5. **Transaction Service** consumes the payment event, updates the transaction to Completed or Failed

## Tech Stack

| Layer | Technology | Version |
|-------|-----------|---------|
| Runtime | .NET | 10 |
| Language | C# | 13 |
| Web Framework | ASP.NET Core Minimal APIs | 10 |
| ORM | Entity Framework Core | 10.0.7 |
| Database | PostgreSQL | 18 |
| Message Broker | RabbitMQ | 4.2 (Management) |
| Metrics | prometheus-net | 8.0.0 |
| Monitoring | Prometheus | v3.10.0 |
| Dashboards | Grafana | 12.0.0 |
| DB Admin | pgAdmin | 9 |
| Containerization | Docker Compose | v3.9 |
| Chaos Scripts | PowerShell | 7+ |

## Project Structure

```
src/
├── AccountService/          # Account management (create, credit, debit)
│   ├── Application/         # HTTP handlers
│   ├── Domain/              # Entities
│   └── Infrastructure/      # Persistence, Messaging, Monitoring
├── TransactionService/      # Transaction lifecycle management
│   ├── Application/         # HTTP handlers
│   ├── Domain/              # Entities
│   └── Infrastructure/      # Persistence, Messaging, Monitoring
├── PaymentService/          # Payment processing
│   ├── Application/         # HTTP handlers
│   ├── Domain/              # Entities
│   └── Infrastructure/      # Persistence, Messaging, Monitoring
└── Contracts/               # Shared event contracts (records)

scripts/
├── chaos/                   # Fault injection scripts
├── load/                    # Load generator
└── experiments/             # Full experiment orchestration

monitoring/
├── grafana/                 # Dashboards and datasource provisioning
└── prometheus.yml           # Scrape configuration
```

## Resilience Patterns

All consumers implement configurable fault tolerance:

| Pattern | Description | Configuration |
|---------|-------------|---------------|
| Immediate Retry | Quick retry without delay | `ImmediateRetries` (default: 2) |
| Exponential Backoff | Increasing delay between attempts | `BackoffRetries` (default: 4), `BackoffBaseSeconds` (default: 1) |
| Dead-Letter Queue | Failed messages routed to DLQ after exhausting retries | Automatic |
| Idempotency | Deduplication via `ProcessedMessages` table with unique MessageId | Per consumer |

Retry timeline example (base = 1s):
```
Attempt 1: immediate → Attempt 2: immediate → Attempt 3: +1s → Attempt 4: +2s → Attempt 5: +4s → Attempt 6: +8s → DLQ
```

Fault tolerance can be toggled via feature flag:
```bash
FEATURE_RABBITMQ_TOLERANCE=true   # Full resilience (retry + DLQ)
FEATURE_RABBITMQ_TOLERANCE=false  # Baseline mode (no tolerance)
```

## Getting Started

### Prerequisites

- Docker & Docker Compose
- PowerShell 7+ (for chaos/load scripts)

### Running the System

```bash
# Start all services (builds images + infrastructure)
docker-compose up --build

# Start only monitoring stack
docker-compose -f docker-compose.monitoring.yml up
```

### Quick Test

```bash
# 1. Create an account
curl -X POST http://localhost:8080/accounts \
  -H "Content-Type: application/json" \
  -d '{"ownerId": "550e8400-e29b-41d4-a716-446655440000", "initialBalance": 1000}'

# 2. Perform a debit (triggers the full event chain)
curl -X POST http://localhost:8080/accounts/{accountId}/debit \
  -H "Content-Type: application/json" \
  -d '{"amount": 100}'

# 3. Check metrics
curl http://localhost:8080/metrics
```

### Service Ports

| Service | Port | URL |
|---------|------|-----|
| Account Service | 8080 | http://localhost:8080 |
| Transaction Service | 8081 | http://localhost:8081 |
| Payment Service | 8082 | http://localhost:8082 |
| RabbitMQ Management | 15672 | http://localhost:15672 (guest/guest) |
| Grafana | 3000 | http://localhost:3000 (admin/admin) |
| Prometheus | 9090 | http://localhost:9090 |
| pgAdmin | 5051 | http://localhost:5051 (admin@admin.com/admin) |

## Chaos Engineering

PowerShell scripts simulate real-world failures to validate resilience:

| Scenario | Script | What it does |
|----------|--------|-------------|
| Consumer outage | `Inject-ConsumerOutage.ps1` | Stops/pauses a service container |
| Database failure | `Inject-DatabaseFailure.ps1` | Stops/pauses a PostgreSQL container |
| Intermittent failures | `Inject-IntermittentFailures.ps1` | Repeated short pauses on a container |
| Network latency | `Inject-Latency.ps1` | Adds artificial delay via `tc netem` |
| Message loss | `Inject-MessageLoss.ps1` | Drops a percentage of network packets |

### Running an Experiment

The experiment runner combines load generation with fault injection:

```powershell
./scripts/experiments/Run-Experiment.ps1 `
  -BaseUrl http://localhost:8080 `
  -TransactionsPerSecond 10 `
  -LoadDurationSeconds 120 `
  -InjectAfterSeconds 20 `
  -FaultDurationSeconds 40 `
  -FaultScript ./scripts/chaos/Inject-ConsumerOutage.ps1 `
  -FaultArgs "-ContainerName transaction-service -DurationSeconds 40 -Mode stop" `
  -LogFile scripts/experiments/experiment-log.csv
```

## Observability

### Prometheus Metrics

Each service exposes `/metrics` with:

- `message_processing_total` — counter by service, message type, and outcome
- `message_processing_duration_seconds` — latency histogram
- `message_retry_total` — retry attempts
- `message_dlq_total` — messages sent to dead-letter queue
- `chaos_events_total` — chaos experiment annotations

### Grafana Dashboards

Pre-provisioned dashboards visualize message throughput, processing latency, retry rates, and DLQ activity. Access at http://localhost:3000 after starting the monitoring stack.

## API Reference

Detailed API documentation is available in [`docs/API_DOCUMENTATION_EN.md`](docs/API_DOCUMENTATION_EN.md).

## Network Isolation

Docker Compose enforces network segmentation — each service can only reach its own database and the shared broker/observability networks:

- `broker-net` — RabbitMQ access (internal)
- `account-db-net` — Account Service ↔ PostgreSQL (internal)
- `transaction-db-net` — Transaction Service ↔ PostgreSQL (internal)
- `payment-db-net` — Payment Service ↔ PostgreSQL (internal)
- `observability-net` — Prometheus, Grafana, metrics endpoints

## License

This project is for educational and study purposes.
