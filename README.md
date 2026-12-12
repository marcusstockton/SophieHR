# Sophie HR

This project is really just my first attempt at using Docker and adding/integrating some metrics like ELK logging, Grafana, Redis distributed caching

Its an attempt of mine to write a website that can be used by a HR consultant to manage companies.  
Its a dotnet core 11 api connecting to a postgres 18 instance via docker


## Useful Links:

- [Grafana](http://localhost:3000/)
- [Prometheus](http://localhost:9090/)
- [Kibana](http://localhost:5601/)

## Authentication

- `POST /api/Account` returns a 15-minute JWT access token and a 30-day opaque refresh token.
- `POST /api/Account/refresh` accepts `{ "refreshToken": "..." }` and rotates the refresh token. Reuse of a rotated token revokes its token family.
- `POST /api/Account/revoke` accepts the same body and revokes that refresh-token family. The endpoint returns `204` even for an unknown token.
- Access JWTs are not individually blacklisted; after revocation, an already-issued access token remains valid until its short expiry (plus one minute of clock skew).
- Apply migration `20261207190710_AddRefreshTokens` before enabling these endpoints.

## Secret configuration

No database password or JWT signing key is stored in the tracked appsettings files. The API fails at startup if its database connection string is missing, rejects JWT signing keys shorter than 32 bytes, and requires SMTP credentials/TLS plus an employee-account initial password outside Development. SMTP4dev remains the Development default.

For local API development, set secrets with .NET user-secrets from the repository root:

```powershell
$project = '.\SophieHR.Api\SophieHR.Api.csproj'
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' 'Host=localhost;Port=5433;Database=SophieHR;Username=postgres;Password=<your-local-postgres-password>' --project $project
$jwtKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
dotnet user-secrets set 'JsonWebTokenKeys:IssuerSigningKey' $jwtKey --project $project
dotnet user-secrets set 'EmployeeAccounts:InitialPassword' '<strong-initial-password>' --project $project
```

When `ReseedDummyData` is enabled, also set `SeededUsersPassword` in user-secrets. Keep seeding confined to isolated Development databases. For Docker Compose, copy `.env.example` to `.env`, fill every required value, and keep `.env` untracked; the API connection string must match the Postgres user, database, and password. Production must provide `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASS`, `SMTP_FROM`, and `SMTP_USE_SSL=true` through a secret manager or protected environment variables.

Credentials already committed remain in Git history even after removal from current files. Rotate any signing key, database password, or other credential that may have been used outside disposable local development.

## Production readiness assessment

**Current status: prototype / development-ready, not production-ready.** The solution provides a useful API foundation and Docker-based local services, but the following work is required before a real deployment.

### Strengths

- The API and test project build successfully for .NET 11.
- Unit tests are run in CI and locally with `dotnet test`.
- EF Core migrations and a PostgreSQL-backed data model are present.
- Identity, role-based authorization, JWT authentication, Redis caching, Serilog, Prometheus, and Docker health configuration are included.
- Password policy, password hashing, unique email constraints, and migration-based database startup checks are configured.

### Findings fixed in this review

- Controller routes are now registered in every environment, rather than only in Development.
- A `/health/ready` endpoint is registered and the Docker API health check now uses it.

### High-priority production gaps

1. **Move secrets out of source and configuration.** Current tracked appsettings and seed code no longer contain fixed database/JWT/demo-user passwords. Database and JWT settings are required, and production SMTP credentials/TLS plus employee initial-password configuration are validated. Rotate credentials previously committed or used outside disposable environments; production secrets should come from a managed secret store.
2. **Close tenant/authorization gaps.** The API now enforces company ownership server-side for company, department, employee, note, leave-request, and configuration operations. `Admin` is a global platform role and may access all companies; `CompanyAdmin`, `HRManager`, and `Manager` are scoped to the company associated with their employee record. Ordinary `User` accounts can access their own leave requests; company-scoped management roles can access records within their company. Continue adding cross-company authorization tests as new endpoints are introduced.
3. **Keep token lifetimes and revocation policy appropriate for deployment.** Access JWTs now expire after 15 minutes, clock skew is one minute, and refresh tokens rotate and can be revoked. Consider access-token blacklisting only if immediate access-token invalidation is required.
4. **Remove exception detail and secret values from API responses and logs.** Preserve RFC 7807/problem details, log server-side exceptions, and return safe client messages.
5. **Harden the data and startup path.** Add database-backed health checks and Redis/Elasticsearch startup handling, run migrations deliberately in a deployment job rather than automatically in the API process, and stop reseeding dummy data outside isolated development environments.
6. **Harden upload and API limits.** Validate avatar/logo content types and dimensions, scan or quarantine untrusted files, add payload/rate limits, cancellation tokens, and bounded external API calls.
7. **Replace broad exception handling and catch-and-return behavior.** Let unexpected faults reach the global exception handler while returning meaningful domain errors for concurrency, duplicates, and missing resources.
8. **Secure infrastructure.** Disable Elasticsearch's insecure development settings for deployment, put Grafana/Kibana/Postgres/Redis ports behind a private network or firewall, pin all container image tags, and use Docker secrets or a managed secret store.
9. **Add deployment-grade observability.** Protect metrics, add structured correlation IDs, define retention/alerts, ensure each dependency is represented in readiness/liveness checks, and avoid logging personal or authentication data.
10. **Expand test coverage.** Add integration tests for Identity/JWT, authorization and cross-company access, EF/Npgsql behavior, migrations, Redis, multipart uploads, and the controller HTTP contract. Enforce coverage thresholds and run Test Explorer or `dotnet test` in CI.

### Suggested implementation order

1. Environment-specific configuration and secret rotation
2. Tenant authorization and integration security tests
3. Health, migrations, startup, and database connection hardening
4. HTTPS/TLS and infrastructure network isolation
5. Error handling, uploads, rate limits, and external-service resilience
6. CI/CD, coverage gates, dependency scanning, container scanning, and deployment smoke tests

### Verification

- Unit-test project builds successfully.
- The current suite reports: **25 passed, 0 failed**.
- Add integration and security tests before production sign-off.