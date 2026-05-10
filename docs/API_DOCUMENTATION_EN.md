# Financial Microservices - Complete API Documentation

## 📋 Table of Contents
1. [Contracts](#contracts)
2. [AccountService](#accountservice)
3. [TransactionService](#transactionservice)
4. [PaymentService](#paymentservice)

---

## Contracts

Shared project containing event contracts for asynchronous communication via RabbitMQ.

### 📦 Events

#### `AccountDebitedEvent`
**Location:** `src/Contracts/Events/AccountDebitedEvent.cs`

```csharp
public sealed record AccountDebitedEvent(
    Guid AccountId, 
    decimal Amount, 
    DateTimeOffset DebitedAt
);
```

**Description:** Event published by AccountService when a debit is approved.

**Properties:**
- `AccountId` (Guid): Unique account identifier
- `Amount` (decimal): Debit amount
- `DebitedAt` (DateTimeOffset): Date/time of debit in UTC

**Flow:** AccountService → RabbitMQ → TransactionService

---

#### `TransactionCreatedEvent`
**Location:** `src/Contracts/Events/TransactionCreatedEvent.cs`

```csharp
public sealed record TransactionCreatedEvent(
    Guid TransactionId, 
    Guid AccountId, 
    decimal Amount, 
    DateTimeOffset CreatedAt
);
```

**Description:** Event published by TransactionService after creating a transaction.

**Properties:**
- `TransactionId` (Guid): Unique transaction identifier
- `AccountId` (Guid): Associated account identifier
- `Amount` (decimal): Transaction amount
- `CreatedAt` (DateTimeOffset): Creation date/time in UTC

**Flow:** TransactionService → RabbitMQ → PaymentService

---

#### `PaymentProcessedEvent`
**Location:** `src/Contracts/Events/PaymentProcessedEvent.cs`

```csharp
public sealed record PaymentProcessedEvent(
    Guid PaymentId, 
    Guid TransactionId, 
    string Status, 
    DateTimeOffset ProcessedAt
);
```

**Description:** Event published by PaymentService after processing a payment.

**Properties:**
- `PaymentId` (Guid): Unique payment identifier
- `TransactionId` (Guid): Associated transaction identifier
- `Status` (string): Payment status (e.g., "Processed", "Failed")
- `ProcessedAt` (DateTimeOffset): Processing date/time in UTC

---

## AccountService

Manages user accounts, balances, and debit/credit operations.

### 📊 Database

**Provider:** PostgreSQL  
**Connection String:** `Host=postgres-account;Port=5432;Database=account_db;Username=account_user;Password=account_pass`

### 🏗️ Entities

#### `Account`
**Location:** `src/AccountService/Domain/Entities/Account.cs`

```csharp
public sealed class Account
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public decimal Balance { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
```

**Description:** Represents a bank account.

**Properties:**
- `Id` (Guid): Unique account identifier (Primary Key)
- `OwnerId` (Guid): Account owner identifier
- `Balance` (decimal): Current account balance
- `CreatedAt` (DateTimeOffset): Creation date/time

---

### 🔌 Infrastructure

#### `AccountDbContext`
**Location:** `src/AccountService/Infrastructure/Persistence/AccountDbContext.cs`

```csharp
public sealed class AccountDbContext : DbContext
{
    public DbSet<Account> Accounts => Set<Account>();
}
```

**Description:** Entity Framework Core context for database operations.

**DbSets:**
- `Accounts`: Collection of accounts

---

#### `RabbitMqOptions`
**Location:** `src/AccountService/Infrastructure/Messaging/RabbitMqOptions.cs`

```csharp
public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMQ";
    public string HostName { get; set; } = "rabbitmq";
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
}
```

**Description:** RabbitMQ connection settings (loaded from `appsettings.json`).

**Properties:**
- `HostName`: RabbitMQ server address
- `UserName`: Authentication username
- `Password`: Authentication password

---

#### `RabbitMqConstants`
**Location:** `src/AccountService/Infrastructure/Messaging/RabbitMqConstants.cs`

```csharp
public static class RabbitMqConstants
{
    public const string AccountExchange = "accounts.exchange";
    public const string AccountDebitedRoutingKey = "account.debited";
}
```

**Description:** Constants for exchange and routing key names.

**Constants:**
- `AccountExchange`: Exchange for account events
- `AccountDebitedRoutingKey`: Routing key for debit event

---

#### `RabbitMqConnectionFactory`
**Location:** `src/AccountService/Infrastructure/Messaging/RabbitMqConnectionFactory.cs`

```csharp
public sealed class RabbitMqConnectionFactory
{
    private readonly RabbitMqOptions _options;

    public RabbitMqConnectionFactory(IOptions<RabbitMqOptions> options)
    {
        _options = options.Value;
    }

    public IConnection CreateConnection()
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.HostName,
            UserName = _options.UserName,
            Password = _options.Password
        };
        return factory.CreateConnection();
    }
}
```

**Description:** Factory for creating RabbitMQ connections.

**Methods:**
- `CreateConnection()`: Creates a new RabbitMQ connection with configured credentials

---

#### `AccountEventPublisher`
**Location:** `src/AccountService/Infrastructure/Messaging/AccountEventPublisher.cs`

```csharp
public sealed class AccountEventPublisher
{
    private readonly RabbitMqConnectionFactory _connectionFactory;

    public AccountEventPublisher(RabbitMqConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public void PublishAccountDebited(AccountDebitedEvent message)
    {
        using var connection = _connectionFactory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.ExchangeDeclare(RabbitMqConstants.AccountExchange, ExchangeType.Topic, durable: true);

        var payload = JsonSerializer.SerializeToUtf8Bytes(message);
        var properties = channel.CreateBasicProperties();
        properties.ContentType = "application/json";

        channel.BasicPublish(RabbitMqConstants.AccountExchange, RabbitMqConstants.AccountDebitedRoutingKey, properties, payload);
    }
}
```

**Description:** Publisher for account debit events.

**Methods:**
- `PublishAccountDebited(AccountDebitedEvent message)`: Publishes a debit event to RabbitMQ
  - Creates durable Topic-type exchange
  - Serializes event to JSON
  - Publishes with `account.debited` routing key

---

#### `MessagingMetrics`
**Location:** `src/AccountService/Infrastructure/Monitoring/MessagingMetrics.cs`

```csharp
public static class MessagingMetrics
{
    private const string ServiceName = "account-service";

    private static readonly Counter MessageProcessingTotal;
    private static readonly Histogram MessageProcessingDurationSeconds;
    private static readonly Counter MessageRetryTotal;
    private static readonly Counter MessageDlqTotal;
    private static readonly Counter ChaosEventsTotal;

    public static void RecordSuccess(string messageType, double durationSeconds);
    public static void RecordError(string messageType);
    public static void RecordRetry(string messageType);
    public static void RecordDlq(string messageType);
    public static void RecordChaosEvent(string fault, string phase);
}
```

**Description:** Prometheus metrics for event monitoring.

**Methods:**
- `RecordSuccess(messageType, durationSeconds)`: Records successful processing
- `RecordError(messageType)`: Records processing error
- `RecordRetry(messageType)`: Records retry attempt
- `RecordDlq(messageType)`: Records message sent to Dead Letter Queue
- `RecordChaosEvent(fault, phase)`: Records fault injection marker

**Exposed Metrics:**
- `message_processing_total`: Message processing counter (labels: service, message_type, outcome)
- `message_processing_duration_seconds`: Latency histogram (labels: service, message_type)
- `message_retry_total`: Retry counter (labels: service, message_type)
- `message_dlq_total`: DLQ messages counter (labels: service, message_type)
- `chaos_events_total`: Experiment markers (labels: service, fault, phase)

---

### 📝 Application

#### `AccountServiceHandlers`
**Location:** `src/AccountService/Application/AccountServiceHandlers.cs`

```csharp
public static class AccountServiceHandlers
{
    public static async Task<IResult> CreateAsync(
        AccountDbContext dbContext, 
        CreateAccountRequest request, 
        CancellationToken cancellationToken);

    public static async Task<IResult> GetBalanceAsync(
        AccountDbContext dbContext, 
        Guid id, 
        CancellationToken cancellationToken);

    public static async Task<IResult> CreditAsync(
        AccountDbContext dbContext, 
        Guid id, 
        AmountRequest request, 
        CancellationToken cancellationToken);

    public static async Task<IResult> DebitAsync(
        AccountDbContext dbContext, 
        Guid id, 
        AmountRequest request, 
        AccountEventPublisher publisher, 
        CancellationToken cancellationToken);
}

public sealed record CreateAccountRequest(Guid OwnerId, decimal InitialBalance);
public sealed record AmountRequest(decimal Amount);
```

**Description:** HTTP handlers for account operations.

**Methods:**

##### `CreateAsync`
**Endpoint:** `POST /accounts`

**Description:** Creates a new account.

**Request:**
```json
{
  "ownerId": "550e8400-e29b-41d4-a716-446655440000",
  "initialBalance": 1000.00
}
```

**Response:**
- **Status:** 201 Created
- **Body:** Account object with generated Id

**Logic:**
1. Creates new account with unique GUID
2. Saves to database
3. Returns created account

---

##### `GetBalanceAsync`
**Endpoint:** `GET /accounts/{id:guid}/balance`

**Description:** Retrieves account balance.

**Response:**
- **Status:** 200 OK / 404 Not Found
- **Body:** `{ "id": "...", "balance": 1000.00 }`

**Logic:**
1. Searches for account by Id
2. Returns 404 if not found
3. Returns Id and balance

---

##### `CreditAsync`
**Endpoint:** `POST /accounts/{id:guid}/credit`

**Description:** Adds credit to an account.

**Request:**
```json
{ "amount": 100.00 }
```

**Response:**
- **Status:** 200 OK / 400 Bad Request / 404 Not Found
- **Body:** `{ "id": "...", "balance": 1100.00 }`

**Validations:**
- Amount must be > 0

**Logic:**
1. Searches for account
2. Validates amount
3. Increases balance
4. Saves changes

---

##### `DebitAsync`
**Endpoint:** `POST /accounts/{id:guid}/debit`

**Description:** Performs account debit (publishes event).

**Request:**
```json
{ "amount": 50.00 }
```

**Response:**
- **Status:** 200 OK / 400 Bad Request / 404 Not Found
- **Body:** `{ "id": "...", "balance": 950.00 }`

**Validations:**
- Amount must be > 0
- Balance must be >= amount

**Logic:**
1. Searches for account
2. Validates amount and balance
3. Decreases balance
4. Saves changes
5. Publishes `AccountDebitedEvent`
6. Records success metric

---

### 🚀 Endpoints

| Method | Route | Description |
|--------|-------|-------------|
| POST | `/accounts` | Create account |
| GET | `/accounts/{id}/balance` | Get balance |
| POST | `/accounts/{id}/credit` | Add credit |
| POST | `/accounts/{id}/debit` | Perform debit |
| GET | `/metrics` | Prometheus metrics |
| POST | `/metrics/chaos/start` | Mark fault start (annotations) |
| POST | `/metrics/chaos/end` | Mark fault end (annotations) |

---

## TransactionService

Manages transactions linked to account debits.

### 📊 Database

**Provider:** PostgreSQL  
**Connection String:** `Host=postgres-transaction;Port=5432;Database=transaction_db;Username=transaction_user;Password=transaction_pass`

### 🏗️ Entities

#### `Transaction`
**Location:** `src/TransactionService/Domain/Entities/Transaction.cs`

```csharp
public sealed class Transaction
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public decimal Amount { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}
```

**Description:** Represents a debit/credit transaction.

**Properties:**
- `Id` (Guid): Unique identifier
- `AccountId` (Guid): Account reference
- `Amount` (decimal): Transaction amount
- `Type` (string): Type ("Debit", "Credit")
- `Status` (string): Current status ("Pending", "Completed", "Failed")
- `CreatedAt` (DateTimeOffset): Creation date/time

---

#### `ProcessedMessage`
**Location:** `src/TransactionService/Infrastructure/Persistence/ProcessedMessage.cs`

```csharp
public sealed class ProcessedMessage
{
    public Guid Id { get; set; }
    public string MessageId { get; set; } = string.Empty;
    public DateTimeOffset ProcessedAt { get; set; }
}
```

**Description:** Tracks processed messages for idempotency.

**Properties:**
- `Id` (Guid): Unique identifier
- `MessageId` (string): RabbitMQ message hash/Id (unique index)
- `ProcessedAt` (DateTimeOffset): Processing date/time

---

### 🔌 Infrastructure

#### `TransactionDbContext`
**Location:** `src/TransactionService/Infrastructure/Persistence/TransactionDbContext.cs`

```csharp
public sealed class TransactionDbContext : DbContext
{
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProcessedMessage>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.MessageId).IsUnique();
            entity.Property(x => x.MessageId).HasMaxLength(128);
        });
    }
}
```

**Description:** Context with idempotency support via ProcessedMessages.

---

#### `RabbitMqConstants`
**Location:** `src/TransactionService/Infrastructure/Messaging/RabbitMqConstants.cs`

```csharp
public static class RabbitMqConstants
{
    public const string AccountExchange = "accounts.exchange";
    public const string TransactionExchange = "transactions.exchange";
    public const string AccountDebitedQueue = "transaction-service.account-debited";
    public const string AccountDebitedRoutingKey = "account.debited";
    public const string TransactionCreatedRoutingKey = "transaction.created";

    // DLQ
    public const string AccountDebitedDeadLetterExchange = "transaction-service.dlx";
    public const string AccountDebitedDeadLetterQueue = "transaction-service.account-debited.dlq";
    public const string AccountDebitedDeadLetterRoutingKey = "account.debited.dlq";
}
```

**Description:** Messaging constants including DLQ.

---

#### `AccountDebitedConsumer`
**Location:** `src/TransactionService/Infrastructure/Messaging/AccountDebitedConsumer.cs`

```csharp
public sealed class AccountDebitedConsumer : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly RabbitMqConnectionFactory _connectionFactory;
    private readonly ILogger<AccountDebitedConsumer> _logger;
    private IConnection? _connection;
    private IModel? _channel;

    public AccountDebitedConsumer(IServiceProvider serviceProvider, RabbitMqConnectionFactory connectionFactory, ILogger<AccountDebitedConsumer> logger);

    protected override Task ExecuteAsync(CancellationToken stoppingToken);

    private async Task ProcessMessageAsync(
        AccountDebitedEvent message,
        string messageId,
        CancellationToken cancellationToken,
        Func<IServiceScope, TransactionEventPublisher> publisherResolver);

    private static string GetMessageId(BasicDeliverEventArgs args);
    private static int GetIntEnvironment(string name, int defaultValue);

    public override void Dispose();
}
```

**Description:** Consumer with fault tolerance, retry, and idempotency.

**Features:**
- ✅ Immediate retry (configurable)
- ✅ Exponential backoff retry
- ✅ Dead Letter Queue (DLQ)
- ✅ Idempotency via MessageId
- ✅ Structured logging
- ✅ Prometheus metrics

**Environment Variables:**
- `FEATURE_RABBITMQ_TOLERANCE`: Enable/disable tolerance (true/false)
- `RABBITMQ_IMMEDIATE_RETRIES`: Number of immediate retries (default: 2)
- `RABBITMQ_BACKOFF_RETRIES`: Number of backoff retries (default: 4)
- `RABBITMQ_BACKOFF_BASE_SECONDS`: Exponential base in seconds (default: 1)

**Processing Flow:**

1. **Receives message** from RabbitMQ
2. **Validates** if not null
3. **Checks baseline mode** (without tolerance):
   - If disabled: processes and acks directly
   - Records success/error in metrics
4. **Tolerance mode**:
   - Attempts processing up to N times
   - If success: ack and return
   - If error:
     - Immediate retries (attempts 1-2)
     - Exponential backoff retries (attempts 3-6)
     - If all fail: reject and send to DLQ
5. **Records metrics** at each step

**ProcessMessageAsync Logic:**
1. Checks idempotency via MessageId
2. If already processed: returns (silent success)
3. Creates Transaction with Pending status
4. Records ProcessedMessage (marks as processed)
5. Publishes TransactionCreatedEvent
6. Records success metric

---

#### `TransactionEventPublisher`
**Location:** `src/TransactionService/Infrastructure/Messaging/TransactionEventPublisher.cs`

```csharp
public sealed class TransactionEventPublisher
{
    private readonly RabbitMqConnectionFactory _connectionFactory;

    public TransactionEventPublisher(RabbitMqConnectionFactory connectionFactory);

    public void PublishTransactionCreated(TransactionCreatedEvent message);
}
```

**Description:** Publisher for transaction created events.

**Methods:**
- `PublishTransactionCreated(message)`: Publishes to PaymentService queue

---

#### `MessagingMetrics`
**Location:** `src/TransactionService/Infrastructure/Monitoring/MessagingMetrics.cs`

```csharp
public static class MessagingMetrics
{
    private const string ServiceName = "transaction-service";

    public static void RecordSuccess(string messageType, double durationSeconds);
    public static void RecordError(string messageType);
    public static void RecordRetry(string messageType);
    public static void RecordDlq(string messageType);
    public static void RecordChaosEvent(string fault, string phase);
}
```

**Metrics** (same as AccountService + retries/DLQ):
- `message_processing_total`
- `message_processing_duration_seconds`
- `message_retry_total` ✨
- `message_dlq_total` ✨
- `chaos_events_total`

---

### 📝 Application

#### `TransactionServiceHandlers`
**Location:** `src/TransactionService/Application/TransactionServiceHandlers.cs`

```csharp
public static class TransactionServiceHandlers
{
    public static async Task<IResult> CreateAsync(
        TransactionDbContext dbContext, 
        CreateTransactionRequest request, 
        CancellationToken cancellationToken);

    public static async Task<IResult> GetByIdAsync(
        TransactionDbContext dbContext, 
        Guid id, 
        CancellationToken cancellationToken);

    public static async Task<IResult> UpdateStatusAsync(
        TransactionDbContext dbContext, 
        Guid id, 
        UpdateTransactionStatusRequest request, 
        CancellationToken cancellationToken);
}

public sealed record CreateTransactionRequest(Guid AccountId, decimal Amount, string Type);
public sealed record UpdateTransactionStatusRequest(string Status);
```

**Description:** Handlers for direct transaction management (without events).

##### `CreateAsync`
**Endpoint:** `POST /transactions`

**Request:**
```json
{
  "accountId": "550e8400-e29b-41d4-a716-446655440000",
  "amount": 100.00,
  "type": "Debit"
}
```

**Response:** 201 Created with Transaction

---

##### `GetByIdAsync`
**Endpoint:** `GET /transactions/{id:guid}`

**Response:** 200 OK with Transaction or 404

---

##### `UpdateStatusAsync`
**Endpoint:** `PUT /transactions/{id:guid}/status`

**Request:**
```json
{ "status": "Completed" }
```

**Response:** 200 OK with updated Transaction

---

### 🚀 Endpoints

| Method | Route | Description |
|--------|-------|-------------|
| POST | `/transactions` | Create transaction |
| GET | `/transactions/{id}` | Get transaction |
| PUT | `/transactions/{id}/status` | Update status |
| GET | `/metrics` | Prometheus metrics |
| POST | `/metrics/chaos/start` | Mark fault start |
| POST | `/metrics/chaos/end` | Mark fault end |

---

## PaymentService

Processes payments for created transactions.

### 📊 Database

**Provider:** PostgreSQL  
**Connection String:** `Host=postgres-payment;Port=5432;Database=payment_db;Username=payment_user;Password=payment_pass`

### 🏗️ Entities

#### `Payment`
**Location:** `src/PaymentService/Domain/Entities/Payment.cs`

```csharp
public sealed class Payment
{
    public Guid Id { get; set; }
    public Guid TransactionId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset? ProcessedAt { get; set; }
}
```

**Description:** Represents a transaction payment.

**Properties:**
- `Id` (Guid): Unique identifier
- `TransactionId` (Guid): Transaction reference
- `Status` (string): Status ("Pending", "Processed", "Failed")
- `ProcessedAt` (DateTimeOffset?): Processing date/time

---

#### `ProcessedMessage`
**Identical to TransactionService.**

---

### 🔌 Infrastructure

#### `PaymentDbContext`
**Location:** `src/PaymentService/Infrastructure/Persistence/PaymentDbContext.cs`

**Identical to TransactionDbContext** with ProcessedMessages support.

---

#### `RabbitMqConstants`
**Location:** `src/PaymentService/Infrastructure/Messaging/RabbitMqConstants.cs`

```csharp
public static class RabbitMqConstants
{
    public const string TransactionExchange = "transactions.exchange";
    public const string PaymentExchange = "payments.exchange";
    public const string TransactionCreatedQueue = "payment-service.transaction-created";
    public const string TransactionCreatedRoutingKey = "transaction.created";
    public const string PaymentProcessedRoutingKey = "payment.processed";

    // DLQ
    public const string TransactionCreatedDeadLetterExchange = "payment-service.dlx";
    public const string TransactionCreatedDeadLetterQueue = "payment-service.transaction-created.dlq";
    public const string TransactionCreatedDeadLetterRoutingKey = "transaction.created.dlq";
}
```

---

#### `TransactionCreatedConsumer`
**Location:** `src/PaymentService/Infrastructure/Messaging/TransactionCreatedConsumer.cs`

**Structure identical to AccountDebitedConsumer:**
- Immediate retry + exponential backoff
- DLQ
- Idempotency
- Prometheus metrics
- Structured logging

**Processing:**
1. Receives `TransactionCreatedEvent`
2. Creates `Payment` with "Processed" status
3. Records `ProcessedMessage` for idempotency
4. Publishes `PaymentProcessedEvent`
5. Returns success or sends to DLQ

---

#### `PaymentEventPublisher`
**Location:** `src/PaymentService/Infrastructure/Messaging/PaymentEventPublisher.cs`

```csharp
public sealed class PaymentEventPublisher
{
    private readonly RabbitMqConnectionFactory _connectionFactory;

    public PaymentEventPublisher(RabbitMqConnectionFactory connectionFactory);

    public void PublishPaymentProcessed(PaymentProcessedEvent message);
}
```

---

#### `MessagingMetrics`
**Identical to TransactionService** (with retries/DLQ).

---

### 📝 Application

#### `PaymentServiceHandlers`
**Location:** `src/PaymentService/Application/PaymentServiceHandlers.cs`

```csharp
public static class PaymentServiceHandlers
{
    public static async Task<IResult> CreateAsync(
        PaymentDbContext dbContext, 
        CreatePaymentRequest request, 
        CancellationToken cancellationToken);

    public static async Task<IResult> GetByIdAsync(
        PaymentDbContext dbContext, 
        Guid id, 
        CancellationToken cancellationToken);

    public static async Task<IResult> UpdateStatusAsync(
        PaymentDbContext dbContext, 
        Guid id, 
        UpdatePaymentStatusRequest request, 
        CancellationToken cancellationToken);
}

public sealed record CreatePaymentRequest(Guid TransactionId);
public sealed record UpdatePaymentStatusRequest(string Status);
```

**Same structure as TransactionServiceHandlers.**

---

### 🚀 Endpoints

| Method | Route | Description |
|--------|-------|-------------|
| POST | `/payments` | Create payment |
| GET | `/payments/{id}` | Get payment |
| PUT | `/payments/{id}/status` | Update status |
| GET | `/metrics` | Prometheus metrics |
| POST | `/metrics/chaos/start` | Mark fault start |
| POST | `/metrics/chaos/end` | Mark fault end |

---

## 🔄 Complete Event Flow

```
1. Client → POST /accounts/{id}/debit
   ↓
2. AccountService publishes AccountDebitedEvent
   ↓
3. TransactionService consumes (retry + idempotency)
   - Creates Transaction (Pending)
   - Publishes TransactionCreatedEvent
   ↓
4. PaymentService consumes (retry + idempotency)
   - Creates Payment (Processed)
   - Publishes PaymentProcessedEvent
   ↓
5. ✅ Complete cycle (no listeners, can monitor via /metrics)
```

---

## 📡 Monitoring

### Prometheus Scrape Targets

```yaml
- job_name: "account-service"
  metrics_path: "/metrics"
  static_configs:
    - targets: ["account-service:8080"]

- job_name: "transaction-service"
  metrics_path: "/metrics"
  static_configs:
    - targets: ["transaction-service:8081"]

- job_name: "payment-service"
  metrics_path: "/metrics"
  static_configs:
    - targets: ["payment-service:8082"]
```

### Exposed Metrics

**Global (all services):**
- `message_processing_total{service, message_type, outcome}`
- `message_processing_duration_seconds_bucket{service, message_type, le}`

**Consumers:**
- `message_retry_total{service, message_type}`
- `message_dlq_total{service, message_type}`
- `chaos_events_total{service, fault, phase}`

**HTTP (prometheus-net):**
- `http_requests_received_total`
- `http_request_duration_seconds`

---

## 🛠️ Configuration Variables

### Fault Tolerance Mode (Feature Flag)

```bash
FEATURE_RABBITMQ_TOLERANCE=true  # Enables retry/DLQ
FEATURE_RABBITMQ_TOLERANCE=false # Baseline mode (no tolerance)
```

### Retry Configuration

```bash
RABBITMQ_IMMEDIATE_RETRIES=2           # Quick retries
RABBITMQ_BACKOFF_RETRIES=4             # Backoff retries
RABBITMQ_BACKOFF_BASE_SECONDS=1        # 1, 2, 4, 8 seconds (exponential)
```

**Example with backoff base=1:**
- Attempt 1: immediate
- Attempt 2: immediate
- Attempt 3: +1s
- Attempt 4: +2s
- Attempt 5: +4s
- Attempt 6: +8s
- Attempt 7: DLQ

---

## 📦 Reference Dependencies

- **prometheus-net.AspNetCore 8.0.0**: Prometheus instrumentation
- **RabbitMQ.Client 6.8.1**: RabbitMQ client
- **EntityFrameworkCore 10.0.7**: ORM
- **Npgsql.EntityFrameworkCore.PostgreSQL 10.0.1**: PostgreSQL provider

---

## 🧪 Local Testing

```bash
# 1. Start containers
docker-compose up --build

# 2. Create account
curl -X POST http://localhost:8080/accounts \
  -H "Content-Type: application/json" \
  -d '{"ownerId": "550e8400-e29b-41d4-a716-446655440000", "initialBalance": 1000}'

# 3. Perform debit (generates events)
curl -X POST http://localhost:8080/accounts/{accountId}/debit \
  -H "Content-Type: application/json" \
  -d '{"amount": 100}'

# 4. Check metrics
curl http://localhost:8080/metrics

# 5. Grafana dashboard
# Access: http://localhost:3000 (admin/admin)
```

