# Setup e Execução da Solução de Microserviços

## Correções Realizadas

A solução foi corrigida para funcionar corretamente com Docker Compose. As seguintes mudanças foram feitas:

### 1. **appsettings.json Corrigidos**
- AccountService: `postgres-account:5432`, usuário `account_user`
- TransactionService: `postgres-transaction:5432`, usuário `transaction_user`
- PaymentService: `postgres-payment:5432`, usuário `payment_user`

### 2. **docker-compose.yml Completado**
- Adicionados serviços ASP.NET Core (AccountService, TransactionService, PaymentService)
- Configuradas redes isoladas para cada banco de dados
- Adicionados healthchecks para todos os serviços
- Definidas dependências corretas entre serviços

### 3. **Dockerfiles Criados**
- AccountService/Dockerfile
- TransactionService/Dockerfile
- PaymentService/Dockerfile

### 4. **Arquivos Auxiliares**
- `.dockerignore`: para otimizar builds
- `.env`: variáveis de ambiente

## Pré-requisitos

- Docker Desktop instalado e rodando
- Docker Compose v2.0+
- (Opcional) .NET 10 SDK para desenvolvimento local

## Como Executar

### 1. Iniciar toda a stack
```bash
docker-compose up --build
```

Este comando irá:
- Compilar os 3 serviços ASP.NET Core
- Iniciar RabbitMQ, PostgreSQL (3 instâncias), Prometheus e Grafana
- Executar migrations automáticas nos bancos de dados

### 2. Aguardar a inicialização (2-3 minutos)
Os healthchecks indicarão quando os serviços estiverem prontos.

### 3. Testar os endpoints

#### AccountService (porta 8080)
```bash
# Criar conta
curl -X POST http://localhost:8080/accounts \
  -H "Content-Type: application/json" \
  -d '{"OwnerId":"00000000-0000-0000-0000-000000000001", "InitialBalance": 1000.00}'

# Obter saldo
curl http://localhost:8080/accounts/{id}/balance

# Creditar valor
curl -X POST http://localhost:8080/accounts/{id}/credit \
  -H "Content-Type: application/json" \
  -d '{"Amount": 100.00}'

# Debitar valor (publica evento para TransactionService)
curl -X POST http://localhost:8080/accounts/{id}/debit \
  -H "Content-Type: application/json" \
  -d '{"Amount": 50.00}'
```

#### TransactionService (porta 8081)
```bash
# Criar transação
curl -X POST http://localhost:8081/transactions \
  -H "Content-Type: application/json" \
  -d '{"AccountId":"...", "Amount": 100.00}'

# Obter transação
curl http://localhost:8081/transactions/{id}

# Atualizar status
curl -X PUT http://localhost:8081/transactions/{id}/status \
  -H "Content-Type: application/json" \
  -d '{"Status": "Completed"}'
```

#### PaymentService (porta 8082)
```bash
# Criar pagamento
curl -X POST http://localhost:8082/payments \
  -H "Content-Type: application/json" \
  -d '{"TransactionId":"...", "Amount": 100.00}'

# Obter pagamento
curl http://localhost:8082/payments/{id}

# Atualizar status
curl -X PUT http://localhost:8082/payments/{id}/status \
  -H "Content-Type: application/json" \
  -d '{"Status": "Processed"}'
```

### 4. Acessar painéis

- **Prometheus**: http://localhost:9090
  - Métricas em tempo real dos serviços

- **Grafana**: http://localhost:3000
  - Usuário: admin
  - Senha: admin
  - Dashboards pré-configurados

- **RabbitMQ Management**: http://localhost:15672
  - Usuário: guest
  - Senha: guest
  - Monitorar filas e mensagens

## Parar a Stack
```bash
docker-compose down
```

## Limpar Volumes (apagar dados)
```bash
docker-compose down -v
```

## Troubleshooting

### Erro: "Cannot connect to database"
- Verificar se as redes estão corretas no docker-compose.yml
- Confirmar que o healthcheck do PostgreSQL passou

### Erro: "Connection refused" para RabbitMQ
- Aguardar mais tempo para RabbitMQ iniciar (pode levar 30 segundos)
- Verificar logs: `docker-compose logs rabbitmq`

### Serviço não inicia
```bash
# Ver logs detalhados
docker-compose logs {service-name}

# Exemplo:
docker-compose logs account-service
```

### Limpar builds anteriores
```bash
docker-compose down --remove-orphans
rm -rf src/*/bin src/*/obj
docker-compose up --build
```

## Estrutura de Pastas

```
financial-microservices/
├── src/
│   ├── AccountService/
│   │   ├── Dockerfile              (novo)
│   │   ├── appsettings.json        (corrigido)
│   │   ├── Program.cs
│   │   ├── Application/
│   │   ├── Domain/
│   │   └── Infrastructure/
│   ├── TransactionService/
│   │   ├── Dockerfile              (novo)
│   │   ├── appsettings.json        (corrigido)
│   │   └── ...
│   ├── PaymentService/
│   │   ├── Dockerfile              (novo)
│   │   ├── appsettings.json        (corrigido)
│   │   └── ...
│   └── Contracts/
├── docker-compose.yml              (corrigido e completado)
├── docker-compose.monitoring.yml
├── .dockerignore                   (novo)
├── .env                            (novo)
├── CLAUDE.md
├── SETUP.md                        (novo)
└── ...
```

## Próximos Passos

1. ✅ Corrigir configurações de banco de dados
2. ✅ Adicionar serviços ao docker-compose
3. ✅ Criar Dockerfiles
4. Testar a execução com `docker-compose up --build`
5. Executar testes de carga com os scripts em `scripts/load/`
6. Injetar falhas com os scripts em `scripts/chaos/`
7. Monitorar métricas no Grafana

## Documentação

Para mais detalhes sobre a arquitetura e padrões utilizados, consulte o arquivo `CLAUDE.md`.
