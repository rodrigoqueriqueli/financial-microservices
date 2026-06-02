# Fluxo Completo de Eventos — Arquitetura de Microsserviços Financeiros

## Visão Geral

O sistema implementa uma cadeia de eventos assíncrona via RabbitMQ, onde cada microsserviço consome um evento, executa sua lógica de domínio, e publica o próximo evento da cadeia. O ciclo completo garante que uma operação de débito percorra todo o pipeline até a finalização da transação.

---

## Diagrama do Fluxo

```
┌──────────────┐       HTTP POST /accounts/{id}/debit
│   Cliente    │ ─────────────────────────────────────────┐
└──────────────┘                                          │
                                                          ▼
┌─────────────────────────────────────────────────────────────────────────┐
│                         DOCKER ENVIRONMENT                              │
│                                                                         │
│  ┌────────────────────┐    ┌──────────────────┐    ┌────────────────┐  │
│  │  Account Service   │    │ Transaction Svc  │    │ Payment Service│  │
│  │                    │    │                  │    │                │  │
│  │ 1. Debita conta    │    │ 3. Cria transação│    │ 5. Cria payment│  │
│  │ 2. Publica evento  │    │ 4. Publica evento│    │ 6. Publica evt │  │
│  │                    │    │ 7. Atualiza status│    │                │  │
│  └─────────┬──────────┘    └───┬──────▲───────┘    └───┬──────▲────┘  │
│            │                   │      │                 │      │       │
│            │                   │      │                 │      │       │
│  ┌─────────▼───────────────────▼──────┴─────────────────▼──────┴────┐  │
│  │                        RabbitMQ (Message Broker)                  │  │
│  │                                                                   │  │
│  │  accounts.exchange ──► transactions.exchange ──► payments.exchange │  │
│  └───────────────────────────────────────────────────────────────────┘  │
│                                                                         │
└─────────────────────────────────────────────────────────────────────────┘
```

---

## Passos Detalhados

### Passo 1 — Requisição HTTP (Entrada)

| Item | Detalhe |
|------|---------|
| **Origem** | Cliente / Load Generator |
| **Destino** | Account Service |
| **Endpoint** | `POST /accounts/{id}/debit` |
| **Payload** | `{ "Amount": 100.00 }` |
| **Ação** | Valida saldo, decrementa a conta |

---

### Passo 2 — Publicação: AccountDebitedEvent

| Item | Detalhe |
|------|---------|
| **Publisher** | Account Service |
| **Exchange** | `accounts.exchange` (topic, durable) |
| **Routing Key** | `account.debited` |
| **Evento** | `AccountDebitedEvent(AccountId, Amount, DebitedAt)` |

---

### Passo 3 — Consumo: AccountDebitedEvent

| Item | Detalhe |
|------|---------|
| **Consumer** | Transaction Service (`AccountDebitedConsumer`) |
| **Queue** | `transaction-service.account-debited` |
| **DLQ** | `transaction-service.account-debited.dlq` |
| **Ação** | Cria entidade `Transaction` com status **"Pending"** |
| **Idempotência** | Sim (tabela `ProcessedMessages`) |
| **Resiliência** | Retry imediato + backoff exponencial + DLQ |

---

### Passo 4 — Publicação: TransactionCreatedEvent

| Item | Detalhe |
|------|---------|
| **Publisher** | Transaction Service |
| **Exchange** | `transactions.exchange` (topic, durable) |
| **Routing Key** | `transaction.created` |
| **Evento** | `TransactionCreatedEvent(TransactionId, AccountId, Amount, CreatedAt)` |

---

### Passo 5 — Consumo: TransactionCreatedEvent

| Item | Detalhe |
|------|---------|
| **Consumer** | Payment Service (`TransactionCreatedConsumer`) |
| **Queue** | `payment-service.transaction-created` |
| **DLQ** | `payment-service.transaction-created.dlq` |
| **Ação** | Cria entidade `Payment` com status **"Processed"** |
| **Idempotência** | Sim (tabela `ProcessedMessages`) |
| **Resiliência** | Retry imediato + backoff exponencial + DLQ |

---

### Passo 6 — Publicação: PaymentProcessedEvent

| Item | Detalhe |
|------|---------|
| **Publisher** | Payment Service |
| **Exchange** | `payments.exchange` (topic, durable) |
| **Routing Key** | `payment.processed` |
| **Evento** | `PaymentProcessedEvent(PaymentId, TransactionId, Status, ProcessedAt)` |

---

### Passo 7 — Consumo: PaymentProcessedEvent (Fechamento do Ciclo)

| Item | Detalhe |
|------|---------|
| **Consumer** | Transaction Service (`PaymentProcessedConsumer`) |
| **Queue** | `transaction-service.payment-processed` |
| **DLQ** | `transaction-service.payment-processed.dlq` |
| **Ação** | Atualiza `Transaction.Status` para **"Completed"** (ou "Failed") |
| **Idempotência** | Sim (tabela `ProcessedMessages`) |
| **Resiliência** | Retry imediato + backoff exponencial + DLQ |

---

## Mapa de Exchanges e Bindings

| Exchange | Tipo | Queue Destino | Routing Key | Serviço Consumidor |
|----------|------|---------------|-------------|-------------------|
| `accounts.exchange` | topic | `transaction-service.account-debited` | `account.debited` | Transaction Service |
| `transactions.exchange` | topic | `payment-service.transaction-created` | `transaction.created` | Payment Service |
| `payments.exchange` | topic | `transaction-service.payment-processed` | `payment.processed` | Transaction Service |

---

## Dead-Letter Queues (DLQ)

| DLX Exchange | Tipo | DLQ Queue | Routing Key | Origem |
|--------------|------|-----------|-------------|--------|
| `transaction-service.dlx` | direct | `transaction-service.account-debited.dlq` | `account.debited.dlq` | AccountDebitedConsumer |
| `transaction-service.payment.dlx` | direct | `transaction-service.payment-processed.dlq` | `payment.processed.dlq` | PaymentProcessedConsumer |
| `payment-service.dlx` | direct | `payment-service.transaction-created.dlq` | `transaction.created.dlq` | TransactionCreatedConsumer |

---

## Mecanismos de Resiliência por Consumer

Todos os consumers implementam os mesmos mecanismos, configuráveis via `Messaging:FaultTolerance`:

| Mecanismo | Descrição | Configuração |
|-----------|-----------|--------------|
| **Retry imediato** | Tentativas sem delay | `ImmediateRetries` (padrão: 2) |
| **Backoff exponencial** | Delay crescente entre tentativas | `BackoffRetries` (padrão: 4), `BackoffBaseSeconds` (padrão: 1) |
| **Dead-Letter Queue** | Mensagens exauridas vão para DLQ | Automático após esgotar retries |
| **Idempotência** | Deduplicação via MessageId | Tabela `ProcessedMessages` com índice único |

---

## Ciclo de Vida da Transação (Status)

```
"Pending" ──────────────────► "Completed"
    │                              ▲
    │  (criada no passo 3)         │  (atualizada no passo 7,
    │                              │   quando payment.Status == "Processed")
    │                              │
    └──────────────────────────────► "Failed"
                                      (quando payment.Status != "Processed")
```

---

## Fluxo Resumido em Uma Linha

```
HTTP Debit → AccountDebitedEvent → TransactionCreatedEvent → PaymentProcessedEvent → Transaction "Completed"
```
