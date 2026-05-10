# Financial Microservices - Complete API Documentation

## 📋 Índice
1. [Contracts](#contracts)
2. [AccountService](#accountservice)
3. [TransactionService](#transactionservice)
4. [PaymentService](#paymentservice)

---

## Contracts

Projeto compartilhado contendo contratos de eventos para comunicação assíncrona via RabbitMQ.

### 📦 Eventos

#### `AccountDebitedEvent`
**Localização:** `src/Contracts/Events/AccountDebitedEvent.cs`

```csharp
public sealed record AccountDebitedEvent(
    Guid AccountId, 
    decimal Amount, 
    DateTimeOffset DebitedAt
);
```

**Descrição:** Evento publicado pelo AccountService quando um débito é aprovado.

**Propriedades:**
- `AccountId` (Guid): Identificador único da conta
- `Amount` (decimal): Valor do débito
- `DebitedAt` (DateTimeOffset): Data/hora do débito em UTC

**Fluxo:** AccountService → RabbitMQ → TransactionService

---

#### `TransactionCreatedEvent`
**Localização:** `src/Contracts/Events/TransactionCreatedEvent.cs`

```csharp
public sealed record TransactionCreatedEvent(
    Guid TransactionId, 
    Guid AccountId, 
    decimal Amount, 
    DateTimeOffset CreatedAt
);
```

**Descrição:** Evento publicado pelo TransactionService após criar uma transação.

**Propriedades:**
- `TransactionId` (Guid): Identificador único da transação
- `AccountId` (Guid): Identificador da conta associada
- `Amount` (decimal): Valor da transação
- `CreatedAt` (DateTimeOffset): Data/hora de criação em UTC

**Fluxo:** TransactionService → RabbitMQ → PaymentService

---

#### `PaymentProcessedEvent`
**Localização:** `src/Contracts/Events/PaymentProcessedEvent.cs`

```csharp
public sealed record PaymentProcessedEvent(
    Guid PaymentId, 
    Guid TransactionId, 
    string Status, 
    DateTimeOffset ProcessedAt
);
```

**Descrição:** Evento publicado pelo PaymentService após processar um pagamento.

**Propriedades:**
- `PaymentId` (Guid): Identificador único do pagamento
- `TransactionId` (Guid): Identificador da transação associada
- `Status` (string): Status do pagamento (ex: "Processed", "Failed")
- `ProcessedAt` (DateTimeOffset): Data/hora do processamento em UTC

---

## AccountService

Gerencia contas de usuários, saldos e operações de débito/crédito.

### 📊 Banco de Dados

**Provedor:** PostgreSQL  
**Connection String:** `Host=postgres-account;Port=5432;Database=account_db;Username=account_user;Password=account_pass`

### 🏗️ Entidades

#### `Account`
**Localização:** `src/AccountService/Domain/Entities/Account.cs`

```csharp
public sealed class Account
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public decimal Balance { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
```

**Descrição:** Representa uma conta bancária.

**Propriedades:**
- `Id` (Guid): Identificador único da conta (Primary Key)
- `OwnerId` (Guid): Identificador do proprietário da conta
- `Balance` (decimal): Saldo atual da conta
- `CreatedAt` (DateTimeOffset): Data/hora de criação

---

### 🔌 Infrastructure

#### `AccountDbContext`
**Localização:** `src/AccountService/Infrastructure/Persistence/AccountDbContext.cs`

```csharp
public sealed class AccountDbContext : DbContext
{
    public DbSet<Account> Accounts => Set<Account>();
}
```

**Descrição:** Context do Entity Framework Core para operações com banco de dados.

**DbSets:**
- `Accounts`: Coleção de contas

---

#### `RabbitMqOptions`
**Localização:** `src/AccountService/Infrastructure/Messaging/RabbitMqOptions.cs`

```csharp
public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMQ";
    public string HostName { get; set; } = "rabbitmq";
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
}
```

**Descrição:** Configurações de conexão RabbitMQ (carregadas de `appsettings.json`).

**Propriedades:**
- `HostName`: Endereço do servidor RabbitMQ
- `UserName`: Usuário para autenticação
- `Password`: Senha para autenticação

---

#### `RabbitMqConstants`
**Localização:** `src/AccountService/Infrastructure/Messaging/RabbitMqConstants.cs`

```csharp
public static class RabbitMqConstants
{
    public const string AccountExchange = "accounts.exchange";
    public const string AccountDebitedRoutingKey = "account.debited";
}
```

**Descrição:** Constantes dos nomes de exchanges e routing keys.

**Constantes:**
- `AccountExchange`: Exchange para eventos de conta
- `AccountDebitedRoutingKey`: Routing key para evento de débito

---

#### `RabbitMqConnectionFactory`
**Localização:** `src/AccountService/Infrastructure/Messaging/RabbitMqConnectionFactory.cs`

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

**Descrição:** Factory para criar conexões com RabbitMQ.

**Métodos:**
- `CreateConnection()`: Cria uma nova conexão com RabbitMQ com as credenciais configuradas

---

#### `AccountEventPublisher`
**Localização:** `src/AccountService/Infrastructure/Messaging/AccountEventPublisher.cs`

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

**Descrição:** Publisher de eventos de débito de conta.

**Métodos:**
- `PublishAccountDebited(AccountDebitedEvent message)`: Publica um evento de débito no RabbitMQ
  - Cria exchange durável do tipo Topic
  - Serializa o evento em JSON
  - Publica com routing key `account.debited`

---

#### `MessagingMetrics`
**Localização:** `src/AccountService/Infrastructure/Monitoring/MessagingMetrics.cs`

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

**Descrição:** Métricas Prometheus para monitoramento de eventos.

**Métodos:**
- `RecordSuccess(messageType, durationSeconds)`: Registra processamento bem-sucedido
- `RecordError(messageType)`: Registra erro de processamento
- `RecordRetry(messageType)`: Registra tentativa de retry
- `RecordDlq(messageType)`: Registra mensagem enviada para Dead Letter Queue
- `RecordChaosEvent(fault, phase)`: Registra marcador de injeção de falha

**Métricas Exponidas:**
- `message_processing_total`: Contador de mensagens processadas (labels: service, message_type, outcome)
- `message_processing_duration_seconds`: Histograma de latência (labels: service, message_type)
- `message_retry_total`: Contador de retries (labels: service, message_type)
- `message_dlq_total`: Contador de mensagens em DLQ (labels: service, message_type)
- `chaos_events_total`: Marcadores de experimentos (labels: service, fault, phase)

---

### 📝 Application

#### `AccountServiceHandlers`
**Localização:** `src/AccountService/Application/AccountServiceHandlers.cs`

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

**Descrição:** Handlers HTTP para operações de conta.

**Métodos:**

##### `CreateAsync`
**Endpoint:** `POST /accounts`

**Descrição:** Cria uma nova conta.

**Request:**
```json
{
  "ownerId": "550e8400-e29b-41d4-a716-446655440000",
  "initialBalance": 1000.00
}
```

**Response:**
- **Status:** 201 Created
- **Body:** Account object com Id gerado

**Lógica:**
1. Cria nova conta com GUID único
2. Salva no banco de dados
3. Retorna conta criada

---

##### `GetBalanceAsync`
**Endpoint:** `GET /accounts/{id:guid}/balance`

**Descrição:** Obtém o saldo de uma conta.

**Response:**
- **Status:** 200 OK / 404 Not Found
- **Body:** `{ "id": "...", "balance": 1000.00 }`

**Lógica:**
1. Busca conta pelo ID
2. Se não encontrar, retorna 404
3. Retorna ID e saldo

---

##### `CreditAsync`
**Endpoint:** `POST /accounts/{id:guid}/credit`

**Descrição:** Adiciona crédito a uma conta.

**Request:**
```json
{ "amount": 100.00 }
```

**Response:**
- **Status:** 200 OK / 400 Bad Request / 404 Not Found
- **Body:** `{ "id": "...", "balance": 1100.00 }`

**Validações:**
- Valor deve ser > 0

**Lógica:**
1. Busca conta
2. Valida valor
3. Aumenta saldo
4. Salva alterações

---

##### `DebitAsync`
**Endpoint:** `POST /accounts/{id:guid}/debit`

**Descrição:** Realiza débito em conta (publica evento).

**Request:**
```json
{ "amount": 50.00 }
```

**Response:**
- **Status:** 200 OK / 400 Bad Request / 404 Not Found
- **Body:** `{ "id": "...", "balance": 950.00 }`

**Validações:**
- Valor deve ser > 0
- Saldo deve ser >= valor

**Lógica:**
1. Busca conta
2. Valida valor e saldo
3. Diminui saldo
4. Salva alterações
5. Publica `AccountDebitedEvent`
6. Registra métrica de sucesso

---

### 🚀 Endpoints

| Método | Rota | Descrição |
|--------|------|-----------|
| POST | `/accounts` | Criar conta |
| GET | `/accounts/{id}/balance` | Obter saldo |
| POST | `/accounts/{id}/credit` | Adicionar crédito |
| POST | `/accounts/{id}/debit` | Realizar débito |
| GET | `/metrics` | Métricas Prometheus |
| POST | `/metrics/chaos/start` | Marcar início de falha (anotações) |
| POST | `/metrics/chaos/end` | Marcar fim de falha (anotações) |

---

## TransactionService

Gerencia transações vinculadas a débitos de contas.

### 📊 Banco de Dados

**Provedor:** PostgreSQL  
**Connection String:** `Host=postgres-transaction;Port=5432;Database=transaction_db;Username=transaction_user;Password=transaction_pass`

### 🏗️ Entidades

#### `Transaction`
**Localização:** `src/TransactionService/Domain/Entities/Transaction.cs`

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

**Descrição:** Representa uma transação de débito/crédito.

**Propriedades:**
- `Id` (Guid): Identificador único
- `AccountId` (Guid): Referência à conta
- `Amount` (decimal): Valor da transação
- `Type` (string): Tipo ("Debit", "Credit")
- `Status` (string): Status atual ("Pending", "Completed", "Failed")
- `CreatedAt` (DateTimeOffset): Data/hora de criação

---

#### `ProcessedMessage`
**Localização:** `src/TransactionService/Infrastructure/Persistence/ProcessedMessage.cs`

```csharp
public sealed class ProcessedMessage
{
    public Guid Id { get; set; }
    public string MessageId { get; set; } = string.Empty;
    public DateTimeOffset ProcessedAt { get; set; }
}
```

**Descrição:** Rastreia mensagens processadas para idempotência.

**Propriedades:**
- `Id` (Guid): Identificador único
- `MessageId` (string): Hash/ID da mensagem RabbitMQ (índice único)
- `ProcessedAt` (DateTimeOffset): Data/hora do processamento

---

### 🔌 Infrastructure

#### `TransactionDbContext`
**Localização:** `src/TransactionService/Infrastructure/Persistence/TransactionDbContext.cs`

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

**Descrição:** Context com suporte a idempotência via ProcessedMessages.

---

#### `RabbitMqConstants`
**Localização:** `src/TransactionService/Infrastructure/Messaging/RabbitMqConstants.cs`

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

**Descrição:** Constantes de mensageria incluindo DLQ.

---

#### `AccountDebitedConsumer`
**Localização:** `src/TransactionService/Infrastructure/Messaging/AccountDebitedConsumer.cs`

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

**Descrição:** Consumer com tolerância a falhas, retry e idempotência.

**Recursos:**
- ✅ Retry imediato (configurável)
- ✅ Retry com backoff exponencial
- ✅ Dead Letter Queue (DLQ)
- ✅ Idempotência via MessageId
- ✅ Logs estruturados
- ✅ Métricas Prometheus

**Variáveis de Ambiente:**
- `FEATURE_RABBITMQ_TOLERANCE`: Habilita/desabilita tolerância (true/false)
- `RABBITMQ_IMMEDIATE_RETRIES`: Número de retries imediatos (default: 2)
- `RABBITMQ_BACKOFF_RETRIES`: Número de retries com backoff (default: 4)
- `RABBITMQ_BACKOFF_BASE_SECONDS`: Base exponencial em segundos (default: 1)

**Fluxo de Processamento:**

1. **Recebe mensagem** do RabbitMQ
2. **Valida** se não é nula
3. **Checa modo baseline** (sem tolerância):
   - Se desabilitado: processa e ack direto
   - Registra sucesso/erro em métricas
4. **Modo com tolerância**:
   - Tenta processar até N vezes
   - Se sucesso: ack e retorna
   - Se erro:
     - Retry imediato (tentativas 1-2)
     - Retry com backoff exponencial (tentativas 3-6)
     - Se todas falham: reject e envia para DLQ
5. **Registra métricas** em cada etapa

**Lógica ProcessMessageAsync:**
1. Verifica idempotência via MessageId
2. Se já processado: retorna (silent success)
3. Cria Transaction com status Pending
4. Registra ProcessedMessage (marca como processado)
5. Publica TransactionCreatedEvent
6. Registra métrica de sucesso

---

#### `TransactionEventPublisher`
**Localização:** `src/TransactionService/Infrastructure/Messaging/TransactionEventPublisher.cs`

```csharp
public sealed class TransactionEventPublisher
{
    private readonly RabbitMqConnectionFactory _connectionFactory;

    public TransactionEventPublisher(RabbitMqConnectionFactory connectionFactory);

    public void PublishTransactionCreated(TransactionCreatedEvent message);
}
```

**Descrição:** Publisher de eventos de transação criada.

**Métodos:**
- `PublishTransactionCreated(message)`: Publica para fila PaymentService

---

#### `MessagingMetrics`
**Localização:** `src/TransactionService/Infrastructure/Monitoring/MessagingMetrics.cs`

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

**Métricas** (iguais ao AccountService + retries/DLQ):
- `message_processing_total`
- `message_processing_duration_seconds`
- `message_retry_total` ✨
- `message_dlq_total` ✨
- `chaos_events_total`

---

### 📝 Application

#### `TransactionServiceHandlers`
**Localização:** `src/TransactionService/Application/TransactionServiceHandlers.cs`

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

**Descrição:** Handlers para gerenciamento direto de transações (sem eventos).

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

**Response:** 201 Created com Transaction

---

##### `GetByIdAsync`
**Endpoint:** `GET /transactions/{id:guid}`

**Response:** 200 OK com Transaction ou 404

---

##### `UpdateStatusAsync`
**Endpoint:** `PUT /transactions/{id:guid}/status`

**Request:**
```json
{ "status": "Completed" }
```

**Response:** 200 OK com Transaction atualizada

---

### 🚀 Endpoints

| Método | Rota | Descrição |
|--------|------|-----------|
| POST | `/transactions` | Criar transação |
| GET | `/transactions/{id}` | Obter transação |
| PUT | `/transactions/{id}/status` | Atualizar status |
| GET | `/metrics` | Métricas Prometheus |
| POST | `/metrics/chaos/start` | Marcar início de falha |
| POST | `/metrics/chaos/end` | Marcar fim de falha |

---

## PaymentService

Processa pagamentos para transações criadas.

### 📊 Banco de Dados

**Provedor:** PostgreSQL  
**Connection String:** `Host=postgres-payment;Port=5432;Database=payment_db;Username=payment_user;Password=payment_pass`

### 🏗️ Entidades

#### `Payment`
**Localização:** `src/PaymentService/Domain/Entities/Payment.cs`

```csharp
public sealed class Payment
{
    public Guid Id { get; set; }
    public Guid TransactionId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset? ProcessedAt { get; set; }
}
```

**Descrição:** Representa um pagamento de uma transação.

**Propriedades:**
- `Id` (Guid): Identificador único
- `TransactionId` (Guid): Referência à transação
- `Status` (string): Status ("Pending", "Processed", "Failed")
- `ProcessedAt` (DateTimeOffset?): Data/hora do processamento

---

#### `ProcessedMessage`
**Idêntica ao TransactionService.**

---

### 🔌 Infrastructure

#### `PaymentDbContext`
**Localização:** `src/PaymentService/Infrastructure/Persistence/PaymentDbContext.cs`

**Idêntica ao TransactionDbContext** com suporte a ProcessedMessages.

---

#### `RabbitMqConstants`
**Localização:** `src/PaymentService/Infrastructure/Messaging/RabbitMqConstants.cs`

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
**Localização:** `src/PaymentService/Infrastructure/Messaging/TransactionCreatedConsumer.cs`

**Estrutura idêntica ao AccountDebitedConsumer:**
- Retry imediato + backoff exponencial
- DLQ
- Idempotência
- Métricas Prometheus
- Logs estruturados

**Processamento:**
1. Recebe `TransactionCreatedEvent`
2. Cria `Payment` com status "Processed"
3. Registra `ProcessedMessage` para idempotência
4. Publica `PaymentProcessedEvent`
5. Retorna sucesso ou envia para DLQ

---

#### `PaymentEventPublisher`
**Localização:** `src/PaymentService/Infrastructure/Messaging/PaymentEventPublisher.cs`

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
**Idêntica ao TransactionService** (com retries/DLQ).

---

### 📝 Application

#### `PaymentServiceHandlers`
**Localização:** `src/PaymentService/Application/PaymentServiceHandlers.cs`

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

**Mesma estrutura que TransactionServiceHandlers.**

---

### 🚀 Endpoints

| Método | Rota | Descrição |
|--------|------|-----------|
| POST | `/payments` | Criar pagamento |
| GET | `/payments/{id}` | Obter pagamento |
| PUT | `/payments/{id}/status` | Atualizar status |
| GET | `/metrics` | Métricas Prometheus |
| POST | `/metrics/chaos/start` | Marcar início de falha |
| POST | `/metrics/chaos/end` | Marcar fim de falha |

---

## 🔄 Fluxo Completo de Eventos

```
1. Cliente → POST /accounts/{id}/debit
   ↓
2. AccountService publica AccountDebitedEvent
   ↓
3. TransactionService consome (retry + idempotência)
   - Cria Transaction (Pending)
   - Publica TransactionCreatedEvent
   ↓
4. PaymentService consome (retry + idempotência)
   - Cria Payment (Processed)
   - Publica PaymentProcessedEvent
   ↓
5. ✅ Ciclo completo (sem listeners, pode monitorar via /metrics)
```

---

## 📡 Monitoramento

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

### Métricas Expostas

**Globais (todos os serviços):**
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

## 🛠️ Variáveis de Configuração

### Modo de Tolerância (Feature Flag)

```bash
FEATURE_RABBITMQ_TOLERANCE=true  # Habilita retry/DLQ
FEATURE_RABBITMQ_TOLERANCE=false # Modo baseline (sem tolerância)
```

### Retry Configuration

```bash
RABBITMQ_IMMEDIATE_RETRIES=2           # Tentativas rápidas
RABBITMQ_BACKOFF_RETRIES=4             # Tentativas com backoff
RABBITMQ_BACKOFF_BASE_SECONDS=1        # 1, 2, 4, 8 segundos (exponencial)
```

**Exemplo com backoff base=1:**
- Tentativa 1: imediata
- Tentativa 2: imediata
- Tentativa 3: +1s
- Tentativa 4: +2s
- Tentativa 5: +4s
- Tentativa 6: +8s
- Tentativa 7: DLQ

---

## 📦 Dependências de Referência

- **prometheus-net.AspNetCore 8.0.0**: Instrumentação Prometheus
- **RabbitMQ.Client 6.8.1**: Cliente RabbitMQ
- **EntityFrameworkCore 10.0.7**: ORM
- **Npgsql.EntityFrameworkCore.PostgreSQL 10.0.1**: Provider PostgreSQL

---

## 🧪 Teste Local

```bash
# 1. Iniciar containers
docker-compose up --build

# 2. Criar conta
curl -X POST http://localhost:8080/accounts \
  -H "Content-Type: application/json" \
  -d '{"ownerId": "550e8400-e29b-41d4-a716-446655440000", "initialBalance": 1000}'

# 3. Fazer débito (gera eventos)
curl -X POST http://localhost:8080/accounts/{accountId}/debit \
  -H "Content-Type: application/json" \
  -d '{"amount": 100}'

# 4. Verificar métricas
curl http://localhost:8080/metrics

# 5. Dashboard Grafana
# Acesso: http://localhost:3000 (admin/admin)
```

