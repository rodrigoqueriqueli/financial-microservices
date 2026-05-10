#!/usr/bin/env bash
# Validates the full financial-microservices stack before load/chaos experiments.
# Run from repo root after `docker-compose up --build`.

set -euo pipefail

# ─── colours ──────────────────────────────────────────────────────────────────
RED='\033[0;31m'; GREEN='\033[0;32m'; YELLOW='\033[1;33m'
CYAN='\033[0;36m'; BOLD='\033[1m'; NC='\033[0m'

PASS=0; FAIL=0; WARN=0
CHECKLIST=()

pass()  { echo -e "  ${GREEN}✓${NC} $1"; PASS=$((PASS+1));  CHECKLIST+=("PASS  | $1"); }
fail()  { echo -e "  ${RED}✗${NC} $1"; FAIL=$((FAIL+1));   CHECKLIST+=("FAIL  | $1"); }
warn()  { echo -e "  ${YELLOW}~${NC} $1"; WARN=$((WARN+1)); CHECKLIST+=("WARN  | $1"); }
header(){ echo -e "\n${BOLD}${CYAN}── $1 ──${NC}"; }

# ─── helpers ──────────────────────────────────────────────────────────────────
http_ok() {
  local label=$1 url=$2
  local code
  code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "$url" 2>/dev/null || echo "000")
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

wait_for_event() {
  # Poll a query endpoint for a count > 0 up to MAX_WAIT seconds.
  local label=$1 url=$2 max_wait=${3:-15}
  local elapsed=0 count=0
  while [[ $elapsed -lt $max_wait ]]; do
    count=$(curl -s --max-time 3 "$url" 2>/dev/null | \
      python3 -c "import sys,json; d=json.load(sys.stdin); print(d.get('count',0))" 2>/dev/null || echo "0")
    [[ "$count" -gt 0 ]] && break
    sleep 1; elapsed=$((elapsed+1))
  done
  if [[ "$count" -gt 0 ]]; then pass "$label (found $count record(s) after ${elapsed}s)"
  else fail "$label (0 records after ${max_wait}s)"; fi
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

vhost_ok=$(curl -s --max-time 5 "$MQ_BASE/vhosts" 2>/dev/null | python3 -c \
  "import sys,json; vs=[v['name'] for v in json.load(sys.stdin)]; print('/' in vs)" 2>/dev/null || echo "False")
if [[ "$vhost_ok" == "True" ]]; then pass "RabbitMQ default vhost present"
else warn "Could not verify default vhost"; fi

# ─── 4. POSTGRESQL DATABASES ──────────────────────────────────────────────────
header "4. PostgreSQL databases"
pg_db_exists "AccountService DB"     postgres-account     account_user     account_db
pg_db_exists "TransactionService DB" postgres-transaction transaction_user transaction_db
pg_db_exists "PaymentService DB"     postgres-payment     payment_user     payment_db

# ─── 5. PROMETHEUS ────────────────────────────────────────────────────────────
header "5. Prometheus"
http_ok "Prometheus UI" "http://localhost:9090"

PROM_QUERY="http://localhost:9090/api/v1/query?query=up"
up_count=$(curl -s --max-time 5 "$PROM_QUERY" 2>/dev/null | \
  python3 -c "import sys,json; d=json.load(sys.stdin); print(len(d['data']['result']))" 2>/dev/null || echo "0")
if [[ "$up_count" -gt 0 ]]; then pass "Prometheus scraping $up_count target(s)"
else fail "Prometheus has 0 'up' targets"; fi

for svc in "account_service" "transaction_service" "payment_service"; do
  metric_label="${svc//_/ }"
  has=$(curl -s --max-time 5 \
    "http://localhost:9090/api/v1/query?query=http_requests_received_total%7Bjob%3D%22${svc}%22%7D" \
    2>/dev/null | python3 -c \
    "import sys,json; d=json.load(sys.stdin); print(len(d['data']['result']))" 2>/dev/null || echo "0")
  if [[ "$has" -gt 0 ]]; then pass "Prometheus has metrics for $metric_label"
  else warn "No http_requests_received_total for $metric_label yet (normal before first request)"; fi
done

# ─── 6. GRAFANA ───────────────────────────────────────────────────────────────
header "6. Grafana"
http_ok "Grafana UI" "http://localhost:3000"

dash_count=$(curl -s --max-time 5 -u admin:admin \
  "http://localhost:3000/api/search?type=dash-db" 2>/dev/null | \
  python3 -c "import sys,json; print(len(json.load(sys.stdin)))" 2>/dev/null || echo "0")
if [[ "$dash_count" -gt 0 ]]; then pass "Grafana has $dash_count provisioned dashboard(s)"
else warn "Grafana has no dashboards yet"; fi

# ─── 7. END-TO-END FLOW ───────────────────────────────────────────────────────
header "7. End-to-end flow"

OWNER_ID=$(python3 -c "import uuid; print(uuid.uuid4())")
echo -e "  ${YELLOW}→${NC} Owner ID: $OWNER_ID"

# 7a. Create account
echo -e "  ${YELLOW}→${NC} Creating account with balance 500.00 ..."
CREATE_RESP=$(curl -s --max-time 5 -X POST \
  -H "Content-Type: application/json" \
  -d "{\"ownerId\":\"$OWNER_ID\",\"initialBalance\":500.00}" \
  http://localhost:8080/accounts 2>/dev/null || echo "")

ACCOUNT_ID=$(echo "$CREATE_RESP" | python3 -c \
  "import sys,json; print(json.load(sys.stdin)['id'])" 2>/dev/null || echo "")

if [[ -n "$ACCOUNT_ID" && "$ACCOUNT_ID" != "None" ]]; then
  pass "Account created (id=$ACCOUNT_ID)"
else
  fail "Account creation failed — response: $CREATE_RESP"
  echo -e "\n${RED}Cannot continue end-to-end test without an account.${NC}"
  ACCOUNT_ID=""
fi

if [[ -n "$ACCOUNT_ID" ]]; then
  # 7b. Check balance
  BAL=$(curl -s --max-time 5 \
    "http://localhost:8080/accounts/$ACCOUNT_ID/balance" 2>/dev/null | \
    python3 -c "import sys,json; print(json.load(sys.stdin)['balance'])" 2>/dev/null || echo "")
  if [[ "$BAL" == "500"* ]]; then pass "Balance endpoint correct (balance=$BAL)"
  else fail "Balance endpoint — got: $BAL"; fi

  # 7c. Debit (triggers event chain)
  echo -e "  ${YELLOW}→${NC} Debiting 100.00 (publishes AccountDebitedEvent) ..."
  DEBIT_RESP=$(curl -s --max-time 5 -X POST \
    -H "Content-Type: application/json" \
    -d '{"amount":100.00}' \
    "http://localhost:8080/accounts/$ACCOUNT_ID/debit" 2>/dev/null || echo "")

  NEW_BAL=$(echo "$DEBIT_RESP" | python3 -c \
    "import sys,json; print(json.load(sys.stdin)['balance'])" 2>/dev/null || echo "")
  if [[ "$NEW_BAL" == "400"* ]]; then pass "Debit processed (new balance=$NEW_BAL)"
  else fail "Debit failed — response: $DEBIT_RESP"; fi

  # 7d. RabbitMQ — messages delivered
  echo -e "  ${YELLOW}→${NC} Waiting up to 10s for RabbitMQ to route messages ..."
  sleep 3
  for queue in "account.events" "transaction.events"; do
    q_info=$(curl -s --max-time 5 \
      "$MQ_BASE/queues/%2F/$queue" 2>/dev/null || echo "{}")
    msg_total=$(echo "$q_info" | python3 -c \
      "import sys,json; d=json.load(sys.stdin); print(d.get('message_stats',{}).get('deliver_get',0))" \
      2>/dev/null || echo "0")
    if [[ "$msg_total" -gt 0 ]]; then pass "RabbitMQ queue '$queue' delivered $msg_total message(s)"
    else warn "RabbitMQ queue '$queue' — 0 delivered (may be first run or queue name differs)"; fi
  done

  # 7e. TransactionService — transaction created by consumer
  echo -e "  ${YELLOW}→${NC} Checking TransactionService for transaction (up to 15s) ..."
  TX_FOUND=false
  for i in $(seq 1 15); do
    TX_RESP=$(curl -s --max-time 5 \
      "http://localhost:8081/transactions?accountId=$ACCOUNT_ID" 2>/dev/null || echo "[]")
    TX_COUNT=$(echo "$TX_RESP" | python3 -c \
      "import sys,json; d=json.load(sys.stdin); print(len(d) if isinstance(d,list) else 0)" \
      2>/dev/null || echo "0")
    if [[ "$TX_COUNT" -gt 0 ]]; then TX_FOUND=true; break; fi
    sleep 1
  done

  # Fallback: query Prometheus for the transaction counter
  if [[ "$TX_FOUND" == "false" ]]; then
    TX_METRIC=$(curl -s --max-time 5 \
      "http://localhost:9090/api/v1/query?query=messages_consumed_total%7Bjob%3D%22transaction_service%22%7D" \
      2>/dev/null | python3 -c \
      "import sys,json; d=json.load(sys.stdin); r=d['data']['result']; print(r[0]['value'][1] if r else '0')" \
      2>/dev/null || echo "0")
    if [[ "$TX_METRIC" != "0" && -n "$TX_METRIC" ]]; then
      TX_FOUND=true
      pass "TransactionService consumed $TX_METRIC message(s) (via Prometheus counter)"
    fi
  else
    pass "TransactionService has $TX_COUNT transaction(s) for account"
  fi
  [[ "$TX_FOUND" == "false" ]] && fail "TransactionService — no transaction found after 15s"

  # 7f. PaymentService — payment processed
  echo -e "  ${YELLOW}→${NC} Checking PaymentService for payment (up to 15s) ..."
  PAY_FOUND=false
  for i in $(seq 1 15); do
    PAY_METRIC=$(curl -s --max-time 5 \
      "http://localhost:9090/api/v1/query?query=messages_consumed_total%7Bjob%3D%22payment_service%22%7D" \
      2>/dev/null | python3 -c \
      "import sys,json; d=json.load(sys.stdin); r=d['data']['result']; print(r[0]['value'][1] if r else '0')" \
      2>/dev/null || echo "0")
    if [[ "$PAY_METRIC" != "0" && -n "$PAY_METRIC" ]]; then PAY_FOUND=true; break; fi
    sleep 1
  done

  if [[ "$PAY_FOUND" == "true" ]]; then pass "PaymentService consumed $PAY_METRIC message(s) (via Prometheus counter)"
  else warn "PaymentService — no message counter yet (event chain may still be in-flight)"; fi

  # 7g. No DLQ messages (errors)
  echo -e "  ${YELLOW}→${NC} Checking dead-letter queues for errors ..."
  dlq_total=0
  for dlq in "account.events.dlq" "transaction.events.dlq" "payment.events.dlq"; do
    dlq_info=$(curl -s --max-time 5 "$MQ_BASE/queues/%2F/$dlq" 2>/dev/null || echo "{}")
    dlq_msgs=$(echo "$dlq_info" | python3 -c \
      "import sys,json; print(json.load(sys.stdin).get('messages',0))" 2>/dev/null || echo "0")
    dlq_total=$((dlq_total + dlq_msgs))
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
