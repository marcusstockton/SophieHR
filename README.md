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

Database credentials and the JWT signing key are not stored in tracked appsettings files. The API requires a database connection string and a JWT signing key of at least 32 bytes. Outside Development, it also requires SMTP credentials with TLS enabled and an employee-account initial password. SMTP4dev is the Docker Compose Development default.

For local API development, set secrets with .NET user-secrets from the repository root:

```powershell
$project = '.\SophieHR.Api\SophieHR.Api.csproj'
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' '<your-local-connection-string>' --project $project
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

### Recently completed hardening

- API routes are registered in every environment, and Docker uses the `/health/ready` endpoint for its API health check.
- Tenant authorization is enforced server-side for company, department, employee, note, leave-request, and configuration operations. `Admin` is a global platform role; `CompanyAdmin`, `HRManager`, and `Manager` are scoped to their employee's company. Ordinary `User` accounts are restricted to their own leave requests.
- Database/JWT credentials and fixed account passwords have been removed from tracked appsettings and seed/account-creation code. Required configuration is validated; see [Secret configuration](#secret-configuration). Rotate credentials previously committed or used outside disposable environments.

### Remaining high-priority production gaps

1. **Review token lifetime and revocation policy.** Access JWTs expire after 15 minutes, clock skew is one minute, and refresh tokens rotate and can be revoked. Consider access-token blacklisting only if immediate access-token invalidation is required.
2. **Harden the data and startup path.** Add database-backed health checks and Redis/Elasticsearch startup handling, run migrations deliberately in a deployment job rather than automatically in the API process, and stop reseeding dummy data outside isolated Development databases.
3. **Harden upload and API limits.** Validate avatar/logo content types and dimensions, scan or quarantine untrusted files, add payload/rate limits, cancellation tokens, and bounded external API calls.
4. **Replace broad exception handling and catch-and-return behavior.** Let unexpected faults reach the global exception handler while returning meaningful domain errors for concurrency, duplicates, and missing resources.
5. **Secure infrastructure.** Disable Elasticsearch's insecure development settings for deployment, put Grafana/Kibana/Postgres/Redis ports behind a private network or firewall, pin all container image tags, and use Docker secrets or a managed secret store.
6. **Add deployment-grade observability.** Protect metrics, add structured correlation IDs, define retention/alerts, ensure each dependency is represented in readiness/liveness checks, and avoid logging personal or authentication data.
7. **Expand test coverage.** Add integration tests for Identity/JWT, authorization and cross-company access, EF/Npgsql behavior, migrations, Redis, multipart uploads, and the controller HTTP contract. Enforce coverage thresholds in CI.
8. **Replace the shared employee initial password with per-user onboarding.** Provide a secure invitation or password-reset flow and require users to choose their own password.

### Suggested implementation order

1. Per-user employee onboarding and password setup
2. Database/Redis/Elasticsearch health, migrations, and startup hardening
3. HTTPS/TLS and infrastructure network isolation
4. Error handling, uploads, rate limits, and external-service resilience
5. CI/CD, coverage gates, dependency scanning, container scanning, and deployment smoke tests

### Verification

- API and unit-test projects build successfully for .NET 11.
- The current unit-test suite reports: **37 passed, 0 failed**.
- Latest Coverlet run: **14.08% line coverage** and **7.11% branch coverage** across the API assembly; prioritize integration and controller authorization tests to improve this baseline.
- Compose YAML and appsettings JSON validate; run integration and security tests before production sign-off.
