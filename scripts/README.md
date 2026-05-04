# Scripts de Chaos Engineering e Carga

## Pré-requisitos
- Docker
- PowerShell 7+
- Containers expostos com nomes conhecidos

## Cenários e scripts

### 1) Indisponibilidade do consumidor
**Como simular:** stop/pause do container do consumidor.

```
./scripts/chaos/Inject-ConsumerOutage.ps1 -ContainerName transaction-service -DurationSeconds 60 -Mode stop
```

**Como verificar:** `docker inspect -f "{{.State.Status}}" <container>`.

### 2) Falhas no banco de dados
**Como simular:** stop/pause do container PostgreSQL.

```
./scripts/chaos/Inject-DatabaseFailure.ps1 -ContainerName transactions_db -DurationSeconds 60 -Mode stop
```

**Como verificar:** `docker inspect -f "{{.State.Status}}" <container>`.

### 3) Falhas intermitentes
**Como simular:** pausas curtas repetidas no container do consumidor.

```
./scripts/chaos/Inject-IntermittentFailures.ps1 -ContainerName payment-service -DurationSeconds 60 -IntervalSeconds 5
```

**Como verificar:** `docker inspect -f "{{.State.Status}}" <container>`.

### 4) Aumento artificial de latência
**Como simular:** `tc netem delay` no container.

```
./scripts/chaos/Inject-Latency.ps1 -ContainerName rabbitmq -DelayMs 2000 -DurationSeconds 60
```

**Como verificar:** `docker exec <container> sh -c "tc qdisc show dev eth0"`.

### 5) Perda de mensagens
**Como simular:** `tc netem loss` no container.

```
./scripts/chaos/Inject-MessageLoss.ps1 -ContainerName rabbitmq -LossPercent 30 -DurationSeconds 60
```

**Como verificar:** `docker exec <container> sh -c "tc qdisc show dev eth0"`.

## Carga

```
./scripts/load/LoadGenerator.ps1 -BaseUrl http://localhost:5000 -TransactionsPerSecond 10 -DurationSeconds 120
```

## Execução de experimento completo

```
./scripts/experiments/Run-Experiment.ps1 \
  -BaseUrl http://localhost:5000 \
  -TransactionsPerSecond 10 \
  -LoadDurationSeconds 120 \
  -InjectAfterSeconds 20 \
  -FaultDurationSeconds 40 \
  -FaultScript ./scripts/chaos/Inject-ConsumerOutage.ps1 \
  -FaultArgs "-ContainerName transaction-service -DurationSeconds 40 -Mode stop" \
  -LogFile scripts/experiments/experiment-log.csv
```
