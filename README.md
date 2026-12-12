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

## Production readiness assessment

**Current status: prototype / development-ready, not production-ready.** The solution provides a useful API foundation and Docker-based local services, but the following work is required before a real deployment.

### Strengths

- 25 MSTest unit tests pass in the `SophieHR.UnitTests` project.
- The API and test project build successfully for .NET 10.
- EF Core migrations and a PostgreSQL-backed data model are present.
- Identity, role-based authorization, JWT authentication, Redis caching, Serilog, Prometheus, and Docker health configuration are included.
- Password policy, password hashing, unique email constraints, and migration-based database startup checks are configured.

### Findings fixed in this review

- Controller routes are now registered in every environment, rather than only in Development.
- A `/health/ready` endpoint is registered and the Docker API health check now uses it.

### High-priority production gaps

1. **Move secrets out of source and configuration.** Replace the committed JWT signing key and seeded credentials, and require database, SMTP, and HERE Maps secrets at startup. Rotate any key or password that has already been used outside a disposable environment.
2. **Close tenant/authorization gaps.** Enforce `CompanyId` server-side for every company, department, employee, note, and leave-request operation. Do not rely only on controller roles or request IDs.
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