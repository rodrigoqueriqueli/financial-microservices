#!/usr/bin/env bash
# Validates the full financial-microservices stack before load/chaos experiments.
# Run from repo root after `docker-compose up --build`.

set -uo pipefail

RED='\033[0;31m'; GREEN='\033[0;32m'; YELLOW='\033[1;33m'
CYAN='\033[0;36m'; BOLD='\033[1m'; NC='\033[0m'

PASS=0; FAIL=0; WARN=0
CHECKLIST=()

pass()  { echo -e "  ${GREEN}✓${NC} $1"; PASS=$((PASS+1));  CHECKLIST+=("PASS  | $1"); }
fail()  { echo -e "  ${RED}✗${NC} $1"; FAIL=$((FAIL+1));   CHECKLIST+=("FAIL  | $1"); }
warn()  { echo -e "  ${YELLOW}~${NC} $1"; WARN=$((WARN+1)); CHECKLIST+=("WARN  | $1"); }
header(){ echo -e "\n${BOLD}${CYAN}── $1 ──${NC}"; }

http_ok() {
  local label=$1 url=$2
  local code
  code=$(curl -s -o /dev/null -w "%{http_code}" -L --max-time 5 "$url" 2>/dev/null || echo "000")
  if [[ "$code" == 2* ]]; then pass "$label (HTTP $code)"
  else fail "$label (HTTP $code — $url)"; fi
}

http_post_ok() {
  local label=$1 url=$2 body=$3 expected=${4:-2}
  local code
  code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 \
    -X POST -H "Content-Type: application/json" -d "$body" "$url" 2>/dev/null || echo "000")
  if [[ "${code:0:1}" == "$expected" ]]; then pass "$label (HTTP $code)"
  else fail "$label (HTTP $code — $url)"; fi
}

container_running() {
  local name=$1
  local state
  state=$(docker inspect --format '{{.State.Status}}' "$name" 2>/dev/null || echo "missing")
  if [[ "$state" == "running" ]]; then pass "Container $name running"
  else fail "Container $name — state: $state"; fi
}

pg_db_exists() {
  local label=$1 container=$2 user=$3 db=$4
  local result
  result=$(docker exec "$container" psql -U "$user" -d "$db" -c "SELECT 1" 2>/dev/null | grep -c "1 row" || echo "0")
  if [[ "$result" -ge 1 ]]; then pass "$label ($db reachable)"
  else fail "$label ($db unreachable in $container)"; fi
}

json_field() {
  # Extract a simple scalar field from JSON: json_field "fieldName" <<< "$json"
  local field=$1
  grep -o "\"${field}\":[^,}]*" | head -1 | sed "s/\"${field}\"://" | tr -d '"' | tr -d ' '
}

json_string_field() {
  # Extract a quoted string field: json_string_field "fieldName" <<< "$json"
  local field=$1
  grep -o "\"${field}\":\"[^\"]*\"" | head -1 | sed "s/\"${field}\":\"//;s/\"$//"
}

# ─── 1. CONTAINERS ────────────────────────────────────────────────────────────
header "1. Container health"
for c in account-service transaction-service payment-service \
          rabbitmq \
          postgres-account postgres-transaction postgres-payment \
          prometheus grafana; do
  container_running "$c"
done

# ─── 2. SERVICE HTTP ENDPOINTS ────────────────────────────────────────────────
header "2. Service HTTP endpoints"
http_ok  "AccountService /metrics"     "http://localhost:8080/metrics"
http_ok  "TransactionService /metrics" "http://localhost:8081/metrics"
http_ok  "PaymentService /metrics"     "http://localhost:8082/metrics"

# ─── 3. RABBITMQ MANAGEMENT API ───────────────────────────────────────────────
header "3. RabbitMQ management API"
MQ_BASE="http://guest:guest@localhost:15672/api"

code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "$MQ_BASE/overview" 2>/dev/null || echo "000")
if [[ "$code" == "200" ]]; then pass "RabbitMQ management API reachable"
else fail "RabbitMQ management API (HTTP $code)"; fi

vhost_ok=$(curl -s --max-time 5 "$MQ_BASE/vhosts" 2>/dev/null | grep -c '"name":"/"' || echo "0")
if [[ "$vhost_ok" -ge 1 ]]; then pass "RabbitMQ default vhost present"
else warn "Could not verify default vhost"; fi

# ─── 4. POSTGRESQL DATABASES ──────────────────────────────────────────────────
header "4. PostgreSQL databases"
pg_db_exists "AccountService DB"     postgres-account     account_user     account_db
pg_db_exists "TransactionService DB" postgres-transaction transaction_user transaction_db
pg_db_exists "PaymentService DB"     postgres-payment     payment_user     payment_db

# ─── 5. PROMETHEUS ────────────────────────────────────────────────────────────
header "5. Prometheus"
http_ok "Prometheus UI" "http://localhost:9090"

up_count=$(curl -s --max-time 5 "http://localhost:9090/api/v1/targets" 2>/dev/null | \
  awk -F'"health":"up"' '{n+=NF-1} END{print n+0}')
if [[ "$up_count" -gt 0 ]]; then pass "Prometheus scraping $up_count target(s)"
else fail "Prometheus has 0 'up' targets"; fi

for svc in "account_service" "transaction_service" "payment_service"; do
  has=$(curl -s --max-time 5 \
    "http://localhost:9090/api/v1/query?query=http_requests_received_total%7Bjob%3D%22${svc}%22%7D" \
    2>/dev/null | awk -F'"__name__"' '{n+=NF-1} END{print n+0}')
  if [[ "$has" -gt 0 ]]; then pass "Prometheus has metrics for ${svc//_/ }"
  else warn "No http_requests_received_total for ${svc//_/ } yet (normal before first request)"; fi
done

# ─── 6. GRAFANA ───────────────────────────────────────────────────────────────
header "6. Grafana"
http_ok "Grafana UI" "http://localhost:3000"

dash_count=$(curl -s --max-time 5 -u admin:admin \
  "http://localhost:3000/api/search?type=dash-db" 2>/dev/null | \
  awk -F'"id":' '{n+=NF-1} END{print n+0}')
if [[ "$dash_count" -gt 0 ]]; then pass "Grafana has $dash_count provisioned dashboard(s)"
else warn "Grafana has no dashboards yet"; fi

# ─── 7. END-TO-END FLOW ───────────────────────────────────────────────────────
header "7. End-to-end flow"

# Generate a UUID without python
OWNER_ID=$(cat /proc/sys/kernel/random/uuid 2>/dev/null || \
  curl -s https://httpbin.org/uuid 2>/dev/null | grep -o '"uuid": "[^"]*"' | sed 's/"uuid": "//;s/"//' || \
  echo "$(date +%s)-$(( RANDOM * RANDOM ))-test")
echo -e "  ${YELLOW}→${NC} Owner ID: $OWNER_ID"

# 7a. Create account
echo -e "  ${YELLOW}→${NC} Creating account with balance 500.00 ..."
CREATE_RESP=$(curl -s --max-time 5 -X POST \
  -H "Content-Type: application/json" \
  -d "{\"ownerId\":\"$OWNER_ID\",\"initialBalance\":500.00}" \
  http://localhost:8080/accounts 2>/dev/null || echo "")

ACCOUNT_ID=$(echo "$CREATE_RESP" | json_string_field "id")

if [[ -n "$ACCOUNT_ID" && "$ACCOUNT_ID" != "null" ]]; then
  pass "Account created (id=$ACCOUNT_ID)"
else
  fail "Account creation failed — response: $CREATE_RESP"
  echo -e "\n${RED}Cannot continue end-to-end test without an account.${NC}"
  ACCOUNT_ID=""
fi

if [[ -n "$ACCOUNT_ID" ]]; then
  # 7b. Check balance
  BAL_RESP=$(curl -s --max-time 5 "http://localhost:8080/accounts/$ACCOUNT_ID/balance" 2>/dev/null || echo "")
  BAL=$(echo "$BAL_RESP" | json_field "balance")
  if [[ "$BAL" == "500"* ]]; then pass "Balance endpoint correct (balance=$BAL)"
  else fail "Balance endpoint — got: $BAL (response: $BAL_RESP)"; fi

  # 7c. Debit (triggers event chain)
  echo -e "  ${YELLOW}→${NC} Debiting 100.00 (publishes AccountDebitedEvent) ..."
  DEBIT_RESP=$(curl -s --max-time 5 -X POST \
    -H "Content-Type: application/json" \
    -d '{"amount":100.00}' \
    "http://localhost:8080/accounts/$ACCOUNT_ID/debit" 2>/dev/null || echo "")

  NEW_BAL=$(echo "$DEBIT_RESP" | json_field "balance")
  if [[ "$NEW_BAL" == "400"* ]]; then pass "Debit processed (new balance=$NEW_BAL)"
  else fail "Debit failed — response: $DEBIT_RESP"; fi

  # 7d. RabbitMQ — messages delivered
  echo -e "  ${YELLOW}→${NC} Waiting up to 10s for RabbitMQ to route messages ..."
  sleep 3
  for queue in "transaction-service.account-debited" "payment-service.transaction-created"; do
    encoded=$(echo "$queue" | sed 's/\./%2E/g')
    q_info=$(curl -s --max-time 5 "$MQ_BASE/queues/%2F/$encoded" 2>/dev/null || echo "{}")
    msg_total=$(echo "$q_info" | json_field "deliver_get")
    msg_total=${msg_total:-0}
    if [[ "$msg_total" -gt 0 ]]; then pass "RabbitMQ queue '$queue' delivered $msg_total message(s)"
    else warn "RabbitMQ queue '$queue' — 0 delivered yet"; fi
  done

  # 7e. TransactionService — verify via Prometheus counter
  echo -e "  ${YELLOW}→${NC} Checking TransactionService consumed messages (up to 15s) ..."
  TX_FOUND=false
  for i in $(seq 1 15); do
    TX_METRIC=$(curl -s --max-time 5 \
      "http://localhost:9090/api/v1/query?query=message_processing_total%7Bjob%3D%22transaction_service%22%7D" \
      2>/dev/null | grep -o '"value":\[[^]]*\]' | head -1 | grep -o '"[0-9][^"]*"' | tail -1 | tr -d '"')
    if [[ -n "$TX_METRIC" && "$TX_METRIC" != "0" ]]; then TX_FOUND=true; break; fi
    sleep 1
  done
  if [[ "$TX_FOUND" == "true" ]]; then pass "TransactionService consumed $TX_METRIC message(s)"
  else fail "TransactionService — message_processing_total still 0 after 15s"; fi

  # 7f. PaymentService — payment processed
  echo -e "  ${YELLOW}→${NC} Checking PaymentService consumed messages (up to 15s) ..."
  PAY_FOUND=false
  for i in $(seq 1 15); do
    PAY_METRIC=$(curl -s --max-time 5 \
      "http://localhost:9090/api/v1/query?query=message_processing_total%7Bjob%3D%22payment_service%22%7D" \
      2>/dev/null | grep -o '"value":\[[^]]*\]' | head -1 | grep -o '"[0-9][^"]*"' | tail -1 | tr -d '"')
    if [[ -n "$PAY_METRIC" && "$PAY_METRIC" != "0" ]]; then PAY_FOUND=true; break; fi
    sleep 1
  done
  if [[ "$PAY_FOUND" == "true" ]]; then pass "PaymentService consumed $PAY_METRIC message(s)"
  else warn "PaymentService — no messages consumed yet (may still be in-flight)"; fi

  # 7g. No DLQ messages (errors)
  echo -e "  ${YELLOW}→${NC} Checking dead-letter queues for errors ..."
  dlq_total=0
  for dlq in "transaction-service.account-debited.dlq" "payment-service.transaction-created.dlq"; do
    encoded=$(echo "$dlq" | sed 's/\./%2E/g')
    dlq_info=$(curl -s --max-time 5 "$MQ_BASE/queues/%2F/$encoded" 2>/dev/null || echo "{}")
    dlq_msgs=$(echo "$dlq_info" | json_field "messages")
    dlq_msgs=${dlq_msgs:-0}
    dlq_total=$((dlq_total + ${dlq_msgs//[^0-9]/0}))
  done
  if [[ "$dlq_total" -eq 0 ]]; then pass "Dead-letter queues are empty (0 failed messages)"
  else fail "Dead-letter queues contain $dlq_total message(s) — inspect RabbitMQ UI"; fi
fi

# ─── SUMMARY ──────────────────────────────────────────────────────────────────
echo -e "\n${BOLD}════════════════════════════════════════${NC}"
echo -e "${BOLD} VALIDATION CHECKLIST${NC}"
echo -e "${BOLD}════════════════════════════════════════${NC}"
for item in "${CHECKLIST[@]}"; do
  case "${item:0:4}" in
    PASS) echo -e "  ${GREEN}✓${NC} ${item:7}" ;;
    FAIL) echo -e "  ${RED}✗${NC} ${item:7}" ;;
    WARN) echo -e "  ${YELLOW}~${NC} ${item:7}" ;;
  esac
done

echo -e "\n${BOLD}────────────────────────────────────────${NC}"
echo -e "  ${GREEN}Passed : $PASS${NC}"
[[ $WARN -gt 0 ]] && echo -e "  ${YELLOW}Warnings: $WARN${NC}"
[[ $FAIL -gt 0 ]] && echo -e "  ${RED}Failed : $FAIL${NC}"
echo -e "${BOLD}────────────────────────────────────────${NC}"

if [[ $FAIL -eq 0 ]]; then
  echo -e "\n${GREEN}${BOLD}Stack is healthy. Ready for experiments.${NC}\n"
  exit 0
else
  echo -e "\n${RED}${BOLD}Fix the failures above before running load tests.${NC}\n"
  exit 1
fi
