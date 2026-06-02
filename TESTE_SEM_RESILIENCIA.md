# Teste SEM Mecanismos de Resiliência

Este guia explica como rodar a stack em modo **baseline** (sem retries, sem backoff, sem DLQ), para comparar o comportamento com e sem resiliência.

---

## O que muda quando a resiliência está desabilitada?

| Aspecto | Com Resiliência (`Enabled: true`) | Sem Resiliência (`Enabled: false`) |
|---------|-----------------------------------|-------------------------------------|
| Retries imediatos | 2 tentativas | Nenhuma |
| Backoff exponencial | 4 tentativas (1s, 2s, 4s, 8s) | Nenhum |
| Dead Letter Queue | Mensagem vai para DLQ após falha total | Não utilizada |
| Comportamento em falha | Tenta até 7x antes de desistir | Fail-fast: falhou, perdeu |

---

## Passo a Passo

### 1. Parar qualquer stack anterior

```bash
docker compose down -v
```

### 2. Subir a stack SEM resiliência

```bash
docker compose -f docker-compose.no-resilience.yml up --build
```

> Este arquivo é idêntico ao `docker-compose.yml` original, mas com `Messaging__FaultTolerance__Enabled: "false"` nos serviços TransactionService e PaymentService.

### 3. Aguardar inicialização (2-3 minutos)

Verifique nos logs que todos os serviços estão healthy:
```bash
docker compose -f docker-compose.no-resilience.yml ps
```

Todos devem mostrar status `(healthy)`.

### 4. Testar o fluxo básico

#### 4.1 Criar uma conta
```bash
curl -X POST http://localhost:8080/accounts ^
  -H "Content-Type: application/json" ^
  -d "{\"OwnerId\":\"00000000-0000-0000-0000-000000000001\", \"InitialBalance\": 1000.00}"
```

> Anote o `id` retornado na resposta.

#### 4.2 Consultar saldo
```bash
curl http://localhost:8080/accounts/{id}/balance
```

#### 4.3 Creditar valor
```bash
curl -X POST http://localhost:8080/accounts/{id}/credit ^
  -H "Content-Type: application/json" ^
  -d "{\"Amount\": 500.00}"
```

#### 4.4 Debitar valor (dispara evento para TransactionService)
```bash
curl -X POST http://localhost:8080/accounts/{id}/debit ^
  -H "Content-Type: application/json" ^
  -d "{\"Amount\": 200.00}"
```

> O débito publica um evento `AccountDebited` no RabbitMQ. O TransactionService consome esse evento e cria uma transação. Sem resiliência, se o consumer falhar, a mensagem é perdida.

#### 4.5 Verificar transações criadas
```bash
curl http://localhost:8081/transactions
```

#### 4.6 Criar transação manualmente
```bash
curl -X POST http://localhost:8081/transactions ^
  -H "Content-Type: application/json" ^
  -d "{\"AccountId\":\"{id-da-conta}\", \"Amount\": 100.00}"
```

#### 4.7 Verificar pagamentos
```bash
curl http://localhost:8082/payments
```

---

## Monitoramento durante o teste

| Painel | URL | Credenciais |
|--------|-----|-------------|
| RabbitMQ | http://localhost:15672 | guest / guest |
| Prometheus | http://localhost:9090 | - |
| Grafana | http://localhost:3000 | admin / admin |

### Métricas úteis no Prometheus

```promql
# Mensagens processadas com sucesso
messaging_success_total

# Erros no processamento
messaging_errors_total

# Retries (deve ser 0 sem resiliência)
messaging_retries_total

# Latência de processamento
messaging_duration_seconds_sum / messaging_duration_seconds_count
```

---

## Simulando falhas (para ver o impacto sem resiliência)

### Derrubar o banco do TransactionService temporariamente
```bash
docker compose -f docker-compose.no-resilience.yml stop postgres-transaction
```

Agora envie um débito:
```bash
curl -X POST http://localhost:8080/accounts/{id}/debit ^
  -H "Content-Type: application/json" ^
  -d "{\"Amount\": 50.00}"
```

> **Resultado esperado**: O evento é publicado, mas o TransactionService falha ao processar (sem retry). A mensagem é perdida.

Restaure o banco:
```bash
docker compose -f docker-compose.no-resilience.yml start postgres-transaction
```

---

## Comparando COM resiliência

Para rodar com resiliência habilitada e comparar:

```bash
docker compose down -v
docker compose up --build
```

O `docker-compose.yml` original já tem `Messaging__FaultTolerance__Enabled: "true"`.

Repita os mesmos testes de falha e observe que:
- Mensagens são retentadas automaticamente
- Após esgotar retries, vão para a Dead Letter Queue
- Nenhuma mensagem é silenciosamente perdida

---

## Parar a stack

```bash
docker compose -f docker-compose.no-resilience.yml down
```

## Limpar volumes (apagar todos os dados)

```bash
docker compose -f docker-compose.no-resilience.yml down -v
```

---

## Alternativa: Desabilitar resiliência no docker-compose.yml original

Se preferir não usar um arquivo separado, basta alterar no `docker-compose.yml`:

```yaml
# De:
Messaging__FaultTolerance__Enabled: "true"

# Para:
Messaging__FaultTolerance__Enabled: "false"
```

Nos serviços `transaction-service` e `payment-service`.
