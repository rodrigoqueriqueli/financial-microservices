#!/bin/bash
# Diagnóstico completo do TCC — Tolerância a falhas em microsserviços

echo "=== DIAGNÓSTICO TCC — Microsserviços Financeiros ==="
echo ""

# 1. Verificar Docker
echo "1️⃣  DOCKER & CONTAINERS"
echo "---"
if command -v docker &> /dev/null; then
  echo "✓ Docker instalado:"
  docker --version
  echo ""
  echo "Containers rodando:"
  docker ps --format "table {{.Names}}\t{{.Status}}\t{{.Ports}}"
else
  echo "✗ Docker NÃO encontrado"
fi
echo ""

# 2. Verificar Docker Compose
echo "2️⃣  DOCKER COMPOSE"
echo "---"
if [ -f "docker-compose.yml" ]; then
  echo "✓ docker-compose.yml encontrado"
  echo ""
  echo "Serviços definidos:"
  grep "^  [a-z]" docker-compose.yml | head -20
else
  echo "✗ docker-compose.yml NÃO encontrado"
fi
echo ""

# 3. Estrutura de pastas .NET
echo "3️⃣  ESTRUTURA .NET"
echo "---"
if [ -f "*.sln" ] || ls *.sln 2>/dev/null; then
  echo "✓ Solution file encontrado:"
  ls -la *.sln
else
  echo "✗ Solution file (.sln) NÃO encontrado"
fi
echo ""

echo "Projetos (.csproj):"
find . -name "*.csproj" -type f | head -10
echo ""

# 4. Conectividade RabbitMQ
echo "4️⃣  RABBITMQ"
echo "---"
if docker ps | grep -q "rabbitmq"; then
  echo "✓ RabbitMQ container rodando"
  echo ""
  echo "Tentando conectar ao RabbitMQ Management (http://localhost:15672)..."
  curl -s -o /dev/null -w "Status HTTP: %{http_code}\n" http://localhost:15672/ || echo "Não conseguiu conectar"
else
  echo "✗ RabbitMQ container NÃO está rodando"
fi
echo ""

# 5. Conectividade PostgreSQL
echo "5️⃣  POSTGRESQL"
echo "---"
if docker ps | grep -q "postgres"; then
  echo "✓ PostgreSQL container rodando"
  echo ""
  echo "Bancos de dados:"
  docker exec $(docker ps -q -f "ancestor=postgres:18") psql -U postgres -l 2>/dev/null | grep -E "accounts_db|transactions_db|payments_db" || echo "Não conseguiu consultar bancos"
else
  echo "✗ PostgreSQL container NÃO está rodando"
fi
echo ""

# 6. Microsserviços .NET rodando
echo "6️⃣  MICROSSERVIÇOS .NET"
echo "---"
SERVICES=("AccountService" "TransactionService" "PaymentService")
for service in "${SERVICES[@]}"; do
  if docker ps | grep -q "$service"; then
    echo "✓ $service container rodando"
    PORT=$(docker ps -f "ancestor=$service" --format "{{.Ports}}" 2>/dev/null | grep -oP '\d+(?=->)' | head -1)
    if [ -n "$PORT" ]; then
      curl -s -o /dev/null -w "  Status HTTP na porta $PORT: %{http_code}\n" http://localhost:$PORT/health || echo "  Não conseguiu conectar"
    fi
  else
    echo "✗ $service container NÃO está rodando"
  fi
done
echo ""

# 7. Prometheus
echo "7️⃣  PROMETHEUS"
echo "---"
if docker ps | grep -q "prometheus"; then
  echo "✓ Prometheus container rodando"
  curl -s -o /dev/null -w "  Status HTTP (porta 9090): %{http_code}\n" http://localhost:9090/ || echo "  Não conseguiu conectar"
else
  echo "✗ Prometheus container NÃO está rodando"
fi
echo ""

# 8. Grafana
echo "8️⃣  GRAFANA"
echo "---"
if docker ps | grep -q "grafana"; then
  echo "✓ Grafana container rodando"
  curl -s -o /dev/null -w "  Status HTTP (porta 3000): %{http_code}\n" http://localhost:3000/ || echo "  Não conseguiu conectar"
else
  echo "✗ Grafana container NÃO está rodando"
fi
echo ""

# 9. Verificar se há código de tolerância a falhas
echo "9️⃣  MECANISMOS DE TOLERÂNCIA A FALHAS"
echo "---"
echo "Procurando por 'retry' no código:"
grep -r "retry\|Retry" --include="*.cs" . 2>/dev/null | wc -l | xargs echo "  Ocorrências de 'retry':"

echo ""
echo "Procurando por 'DLQ\|DeadLetter' no código:"
grep -r "DLQ\|DeadLetter" --include="*.cs" . 2>/dev/null | wc -l | xargs echo "  Ocorrências de 'DLQ':"

echo ""
echo "Procurando por 'Idempotency\|idempotent' no código:"
grep -r "Idempotency\|idempotent" --include="*.cs" . 2>/dev/null | wc -l | xargs echo "  Ocorrências de 'idempotência':"

echo ""

# 10. Verificar se há instrumentation Prometheus
echo "🔟 INSTRUMENTAÇÃO PROMETHEUS"
echo "---"
echo "Procurando por 'prometheus-net' ou 'PrometheusNet':"
grep -r "prometheus-net\|PrometheusNet" --include="*.csproj" . 2>/dev/null | wc -l | xargs echo "  Referências em .csproj:"

echo ""
echo "=== FIM DO DIAGNÓSTICO ==="