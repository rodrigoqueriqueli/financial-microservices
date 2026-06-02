# Security Review Report

**Branch:** master (uncommitted changes)  
**Date:** 2026-05-26  
**Reviewer:** Automated Security Analysis

---

## Summary of Changes

The current diff modifies:
- Docker Compose files (monitoring, no-resilience variant)
- Dockerfiles (Zscaler certificate installation)
- Consumer classes (refactored from env vars to `IOptions<T>`)
- Program.cs (DI registration for FaultToleranceOptions)
- DatabaseInitializer (MigrateAsync → EnsureCreatedAsync)
- Prometheus/Grafana configuration
- New FaultToleranceOptions configuration classes

---

## Findings

### 1. DATA EXPOSURE

**🔴 CRITICAL — Hardcoded credentials committed to source control**  
File: `.env`, Lines 4-5, 8-10, 13-15, 18-20, 35-37  
File: `docker-compose.yml`, Lines 7-8, 34-35, 51-52, 68-69, 108, 110-111, 148, 150-151, 183, 185-186  
File: `docker-compose.no-resilience.yml`, Lines 13-14, 35-36, 52-53, 69-70, 131, 133-134, 163, 165-166, 195, 197-198  
File: `infra/pgadmin/pgpass`, Lines 1-3

```yaml
RABBITMQ_DEFAULT_USER: guest
RABBITMQ_DEFAULT_PASS: guest
POSTGRES_PASSWORD: account_pass
ConnectionStrings__AccountsDatabase: Host=postgres-account;...Password=account_pass
```

All database passwords, RabbitMQ credentials, Grafana admin password, and pgAdmin credentials are hardcoded in plain text in files committed to git. The `.env` file is tracked (confirmed via `git ls-files`). The `pgpass` file contains all three database credentials in plain text.

While this may be acceptable for a local development/academic project, these credentials would be a critical vulnerability if this repository were ever made public or used as a template for production deployment.

**Suggested fix:** Use Docker secrets or environment variable references from a `.env` file that is gitignored. At minimum, add `.env` to `.gitignore` and remove it from git history. For the `pgpass` file, consider using Docker secrets or a vault.

---

**🟡 WARNING — Grafana admin credentials hardcoded with default password**  
File: `docker-compose.monitoring.yml`, Lines 14-15  
File: `docker-compose.no-resilience.yml`, Lines 107-108

```yaml
GF_SECURITY_ADMIN_USER: admin
GF_SECURITY_ADMIN_PASSWORD: admin
```

The Grafana instance uses `admin/admin` as credentials. If the Grafana port (3000) is exposed beyond localhost, any attacker can access the monitoring dashboard and potentially pivot to internal service information.

**Suggested fix:** Use a strong password sourced from environment variables or Docker secrets. Restrict Grafana port binding to `127.0.0.1:3000:3000`.

---

**🟡 WARNING — Corporate SSL inspection certificate (zscaler-root.crt) staged for commit**  
File: `zscaler-root.crt` (untracked)  
File: `src/AccountService/Dockerfile`, Lines 4-6  
File: `src/PaymentService/Dockerfile`, Lines 4-6  
File: `src/TransactionService/Dockerfile`, Lines 4-6

```dockerfile
COPY zscaler-root.crt /usr/local/share/ca-certificates/zscaler-root.crt
RUN update-ca-certificates
```

A corporate SSL inspection root certificate is being copied into Docker images. While the certificate itself is public (not a private key), committing it to a public repository:
1. Reveals the organization uses Zscaler SSL inspection (information disclosure)
2. If accidentally a private key, would be catastrophic
3. Makes the Docker images trust a corporate CA that may not be appropriate for production

**Suggested fix:** Add `zscaler-root.crt` to `.gitignore`. Use build arguments or multi-stage builds to conditionally include the certificate only in development builds. Verify the file contains only the public certificate, not a private key.

---

### 2. AUTHENTICATION & AUTHORIZATION

**🟡 WARNING — No authentication or authorization on any API endpoint**  
File: `src/AccountService/Program.cs`, Lines 35-38  
File: `src/TransactionService/Program.cs`, Lines 37-39  
File: `src/PaymentService/Program.cs`, Lines 37-39

```csharp
app.MapPost("/accounts", AccountServiceHandlers.CreateAsync);
app.MapGet("/accounts/{id:guid}/balance", AccountServiceHandlers.GetBalanceAsync);
app.MapPost("/accounts/{id:guid}/credit", AccountServiceHandlers.CreditAsync);
app.MapPost("/accounts/{id:guid}/debit", AccountServiceHandlers.DebitAsync);
```

All financial endpoints (create accounts, credit, debit, view balances, create transactions, process payments) are completely unauthenticated. Any client with network access can:
- Create arbitrary accounts
- Credit/debit any account
- View any account balance
- Create transactions on behalf of any account

This is a financial system where unauthorized access could lead to direct monetary loss.

**Suggested fix:** Add authentication middleware (JWT Bearer, API keys, or mTLS for service-to-service). Apply `[Authorize]` or `.RequireAuthorization()` to all endpoints. Implement ownership validation (users can only access their own accounts).

---

**🟡 WARNING — Chaos/metrics endpoints exposed without authentication**  
File: `src/AccountService/Program.cs`, Lines 23-34  
File: `src/TransactionService/Program.cs`, Lines 25-36  
File: `src/PaymentService/Program.cs`, Lines 25-36

```csharp
app.MapPost("/metrics/chaos/start", (ChaosMarkerRequest request) => { ... });
app.MapPost("/metrics/chaos/end", (ChaosMarkerRequest request) => { ... });
```

Chaos engineering marker endpoints are exposed without authentication. An attacker could inject false chaos markers into metrics, potentially masking real incidents or triggering false alerts in monitoring dashboards.

**Suggested fix:** Restrict chaos endpoints to internal networks only, or require authentication. Consider removing them from production builds entirely.

---

### 3. INPUT VALIDATION & INJECTION

**🟡 WARNING — No input validation on FaultToleranceOptions configuration values**  
File: `src/PaymentService/Infrastructure/Messaging/FaultToleranceOptions.cs`, Lines 27-37  
File: `src/TransactionService/Infrastructure/Messaging/FaultToleranceOptions.cs`, Lines 27-37

```csharp
public int ImmediateRetries { get; set; } = 2;
public int BackoffRetries { get; set; } = 4;
public int BackoffBaseSeconds { get; set; } = 1;
```

No validation exists for these configuration values. A misconfiguration (e.g., negative values, extremely large retry counts) could cause:
- **Denial of Service**: Setting `ImmediateRetries` or `BackoffRetries` to `int.MaxValue` creates an effectively infinite retry loop
- **Resource exhaustion**: Large `BackoffBaseSeconds` with large retry counts could hold connections/threads indefinitely
- **Unexpected behavior**: Negative values could cause arithmetic exceptions or bypass retry logic

**Suggested fix:** Add `IValidateOptions<FaultToleranceOptions>` implementation with range checks. Ensure `ImmediateRetries >= 0`, `BackoffRetries >= 0`, `BackoffBaseSeconds > 0`, and set reasonable upper bounds (e.g., max 10 retries, max 60s backoff).

---

**🟡 WARNING — No validation on CreateAccountRequest.InitialBalance**  
File: `src/AccountService/Application/AccountServiceHandlers.cs`, Lines 23-36

```csharp
public static async Task<IResult> CreateAsync(AccountDbContext dbContext, CreateAccountRequest request, CancellationToken cancellationToken)
{
    var account = new Account
    {
        Balance = request.InitialBalance, // No validation!
        ...
    };
}
```

The `CreateAsync` handler accepts any `InitialBalance` value without validation. An attacker could:
- Create accounts with negative balances
- Create accounts with `decimal.MaxValue` to cause overflow in subsequent operations
- Create accounts with extremely precise decimal values that may cause rounding issues

**Suggested fix:** Validate that `InitialBalance >= 0` and is within a reasonable range. Consider limiting decimal precision to 2 places for currency.

---

### 4. API SECURITY

**🟡 WARNING — No rate limiting on financial endpoints**  
File: `src/AccountService/Program.cs`  
File: `src/TransactionService/Program.cs`  
File: `src/PaymentService/Program.cs`

No rate limiting middleware is configured on any endpoint. An attacker could:
- Flood the debit endpoint to drain accounts rapidly
- Overwhelm the database with account creation requests
- Cause resource exhaustion through rapid message publishing to RabbitMQ

**Suggested fix:** Add `Microsoft.AspNetCore.RateLimiting` middleware with appropriate limits per endpoint. Financial operations (debit/credit) should have stricter limits than read operations.

---

**🟡 WARNING — Database ports exposed to host network**  
File: `docker-compose.yml`, Lines 37, 54, 71  
File: `docker-compose.no-resilience.yml`, Lines 38, 55, 72

```yaml
ports:
  - "5433:5432"
  - "5434:5432"
  - "5435:5432"
```

All three PostgreSQL instances expose their ports to the host network. Combined with the weak hardcoded passwords, any process on the host (or any machine that can reach the host) can directly connect to the databases, bypassing all application-level access controls.

**Suggested fix:** Remove port mappings for databases in production. If needed for development, bind to localhost only: `127.0.0.1:5433:5432`. The internal Docker networks already provide service-to-service connectivity.

---

**🟡 WARNING — RabbitMQ management interface exposed without network restriction**  
File: `docker-compose.yml`, Line 11  
File: `docker-compose.no-resilience.yml`, Line 17

```yaml
ports:
  - "15672:15672"
```

The RabbitMQ management UI is exposed on port 15672 with default `guest/guest` credentials. An attacker with network access can:
- View all queues, exchanges, and message contents
- Purge queues (causing message loss)
- Create/delete exchanges and bindings
- View connection credentials

**Suggested fix:** Bind to localhost only (`127.0.0.1:15672:15672`), change default credentials, or remove the management port mapping entirely in non-development environments.

---

### 5. DESERIALIZATION

**🟢 SUGGESTION — JSON deserialization of RabbitMQ messages without schema validation**  
File: `src/PaymentService/Infrastructure/Messaging/TransactionCreatedConsumer.cs`  
File: `src/TransactionService/Infrastructure/Messaging/AccountDebitedConsumer.cs`

```csharp
var message = JsonSerializer.Deserialize<TransactionCreatedEvent>(args.Body.Span);
```

Messages from RabbitMQ are deserialized without explicit schema validation. While `System.Text.Json` is safe against common deserialization attacks (unlike `BinaryFormatter` or `Newtonsoft.Json` with `TypeNameHandling`), a malformed or malicious message could still cause unexpected behavior if required fields are null/default.

**Suggested fix:** Add explicit null checks on deserialized message properties before processing. Consider adding a message schema version header for forward compatibility.

---

### 6. DATABASE SECURITY

**🟡 WARNING — EnsureCreatedAsync bypasses migration safety**  
File: `src/AccountService/Infrastructure/Persistence/DatabaseInitializer.cs`, Line 11

```csharp
await dbContext.Database.EnsureCreatedAsync();
```

Changing from `MigrateAsync()` to `EnsureCreatedAsync()` has a security implication: if the database schema needs to be updated (e.g., adding a column with a security constraint, adding an index for access control), `EnsureCreatedAsync()` will silently skip the update on an existing database. This could leave security-relevant schema changes unapplied.

**Suggested fix:** Use `MigrateAsync()` for environments where schema evolution is expected. If `EnsureCreatedAsync()` is intentional for testing, document this clearly and ensure it's not used in production.

---

## Overall Summary

| Severity | Count |
|----------|-------|
| 🔴 CRITICAL | 1 |
| 🟡 WARNING | 10 |
| 🟢 SUGGESTION | 1 |
| ℹ️ NOTE | 0 |

**Verdict: ⚠️ REVIEW REQUIRED**

The most significant security concerns are:

1. **Hardcoded credentials in version control** (CRITICAL) — Database passwords, RabbitMQ credentials, and admin passwords are committed to git in plain text across multiple files.

2. **No authentication on financial endpoints** (WARNING) — All account, transaction, and payment operations are completely unauthenticated, allowing any network-accessible client to perform financial operations.

3. **Exposed infrastructure ports with weak credentials** (WARNING) — PostgreSQL, RabbitMQ management, and Grafana are all exposed with default/weak passwords.

4. **No input validation on account creation** (WARNING) — Negative or overflow-inducing balances can be set.

5. **No rate limiting** (WARNING) — Financial operations can be called without throttling.

**Context note:** This appears to be an academic/study project (TCC - Trabalho de Conclusão de Curso). Many of these findings are acceptable for a local development environment but would be critical blockers for any production deployment. The recommendations above should be prioritized if this code is ever deployed beyond localhost.

**Recommended priority actions:**
1. Add `.env` and `zscaler-root.crt` to `.gitignore` and remove from git tracking
2. Add authentication middleware to all financial endpoints
3. Validate `InitialBalance` in account creation
4. Bind infrastructure ports to localhost only
5. Add options validation for `FaultToleranceOptions`
