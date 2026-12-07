# StikerinApi Template

.NET 10 Web API template with these pieces:

- Controllers → Services → Repositories, with all exception handling in `BaseController`
- PostgreSQL **18+** with **Dapper + stored procedures** for application data, and **UUIDv7** for every id
- **EF Core Identity + JWT** for authentication, and **role-based** authorization (RBAC)
- **OpenTelemetry** traces, metrics and logs exported over **OTLP**
- Strongly typed configuration through `IOptions<T>`

The coding rules are in [AGENTS.md](AGENTS.md). [CLAUDE.md](CLAUDE.md) imports the same rules.

## Getting started

```bash
# 1. Start PostgreSQL and the Aspire dashboard (an OTLP receiver with a UI)
docker compose up -d

# 2. Restore local tools (dotnet-ef)
dotnet tool restore

# 3. Store the development secrets (once per machine, see "Secrets" below)
dotnet user-secrets set "Database:ConnectionString" "Host=localhost;Port=5432;Database=stikerin;Username=postgres;Password=postgres" --project StikerinApi
dotnet user-secrets set "Jwt:SigningKey" "<at least 32 random characters>" --project StikerinApi
dotnet user-secrets set "IdentitySeed:AdminPassword" "Admin123!" --project StikerinApi

# 4. Run the API (Development applies Identity migrations and seeds roles plus an admin user)
dotnet run --project StikerinApi
```

- API: http://localhost:5208
- Swagger UI (Development only): http://localhost:5208/swagger. Log in, then click **Authorize** and paste the `accessToken`.
- OpenAPI document (Development only): http://localhost:5208/openapi/v1.json
- Health: http://localhost:5208/health
- Telemetry UI: http://localhost:18888
- Sample requests: `StikerinApi/StikerinApi.http`

Development seed admin: `admin@stikerin.local` (email in `appsettings.Development.json`, password in user secrets).

> The SQL in `StikerinApi/Data/Scripts` runs automatically only the **first** time the Postgres
> container creates its volume. If you use another PostgreSQL server, run those scripts manually in order.

## Database layout

| Schema     | Owner                    | Access                                   |
|------------|--------------------------|------------------------------------------|
| `identity` | EF Core Identity         | `IdentityService` via `UserManager` etc. |
| `public`   | Application (`products`) | Repositories via Dapper + `sp_*` functions |

PostgreSQL procedures cannot return result sets, so the "stored procedures" are PostgreSQL **functions**.
Npgsql's `EnableStoredProcedureCompatMode` switch lets Dapper call them with `CommandType.StoredProcedure`.

## Configuration

| Section          | Class                  | Notes                                                   |
|------------------|------------------------|---------------------------------------------------------|
| `Database`       | `DatabaseOptions`      | `ConnectionString`, `ApplyMigrationsOnStartup`          |
| `Jwt`            | `JwtOptions`           | `Issuer`, `Audience`, `SigningKey` (32+ chars), expiry  |
| `OpenTelemetry`  | `OpenTelemetryOptions` | OTLP gRPC `Endpoint` (traces, metrics, logs)            |
| `IdentitySeed`   | `IdentitySeedOptions`  | Optional admin user to seed                             |

## Secrets

Secrets are never stored in `appsettings*.json`. They are left empty there, and options validation
(`ValidateOnStart`) stops the app at startup if one is missing.

| Secret                         | Required                    |
|--------------------------------|-----------------------------|
| `Database:ConnectionString`     | yes                         |
| `Jwt:SigningKey`               | yes (32+ characters)        |
| `IdentitySeed:AdminPassword`   | only to seed the admin user |

**Development: user secrets.** The project has a `UserSecretsId`, and ASP.NET Core loads user secrets
automatically when `ASPNETCORE_ENVIRONMENT=Development`. They are stored outside the repository, in
`%APPDATA%\Microsoft\UserSecrets\<id>\secrets.json` on Windows and `~/.microsoft/usersecrets/<id>/secrets.json`
on Linux and macOS.

```bash
dotnet user-secrets list --project StikerinApi
dotnet user-secrets set "Jwt:SigningKey" "<value>" --project StikerinApi
dotnet user-secrets remove "Jwt:SigningKey" --project StikerinApi
```

**Other environments: environment variables** (or your platform's secret store). Use `__` as the section separator:

```bash
Database__ConnectionString="Host=...;Database=...;Username=...;Password=..."
Jwt__SigningKey="<at least 32 random characters>"
IdentitySeed__AdminPassword="<strong password>"
OpenTelemetry__Endpoint="http://otel-collector:4317"
```

> When you create a new project from this template, give it its own `UserSecretsId`. Otherwise every
> copy on the same machine shares one secret store. Delete the `<UserSecretsId>` line from
> `StikerinApi.csproj` and run `dotnet user-secrets init --project StikerinApi`.

## Deployment (Dokploy)

The pipeline is the same as Xpense-API: GitHub Actions builds the image, pushes it to GHCR and tells
Dokploy which image to run. Dokploy never builds anything.

`.github/workflows/build-deploy.yml` runs on every push to `main`, or manually:

1. **verify**: `dotnet build -warnaserror`. Any warning fails the pipeline.
2. **build**: builds the `Dockerfile` for `linux/arm64` and pushes `ghcr.io/<owner>/<repo>:<sha>` and `:latest`.
3. **deploy**: pins the Dokploy application to the `:<sha>` image (`application.saveDockerProvider`) and
   triggers `application.deploy`. To roll back, re-run an older workflow.

### One-time setup

**GitHub → Settings → Secrets and variables → Actions**

| Kind     | Name                     | Value                                                           |
|----------|--------------------------|-----------------------------------------------------------------|
| Variable | `DOKPLOY_URL`            | e.g. `https://dokploy.example.com`                              |
| Variable | `DOKPLOY_APPLICATION_ID` | The Dokploy application id                                      |
| Secret   | `DOKPLOY_API_KEY`        | Dokploy API key                                                 |
| Secret   | `GHCR_USER` *(optional)* | GitHub user that can read the package                           |
| Secret   | `GHCR_TOKEN` *(optional)*| PAT with `read:packages`. Without these, the GHCR package must be public. |

**Dokploy application → Environment**: these are the production values. User secrets apply to Development only.

```bash
Database__ConnectionString=Host=...;Port=5432;Database=...;Username=...;Password=...
Database__ApplyMigrationsOnStartup=true      # applies the EF Core Identity migrations on start
Jwt__SigningKey=<at least 32 random characters>
OpenTelemetry__Endpoint=http://<otel-collector>:4317
IdentitySeed__AdminEmail=<admin email>        # optional: seeds the first admin
IdentitySeed__AdminPassword=<strong password> # optional
```

**Dokploy application → Domains**: route the domain to container port **8080**.

**Database**: PostgreSQL **18+** (for `uuidv7()`). Run the scripts in `StikerinApi/Data/Scripts` in order
on the production database before the first deploy, and again whenever a new script is added. Only the
Identity tables are created by migrations.

The image's `GIT_COMMIT` environment variable and the OpenTelemetry `service.version` attribute both hold
the commit SHA, so traces and logs can be matched to a build.

## Endpoints

| Method | Route                                  | Roles        |
|--------|----------------------------------------|--------------|
| POST   | `/api/v1/auth/register`                | anonymous    |
| POST   | `/api/v1/auth/login`                   | anonymous    |
| GET    | `/api/v1/auth/me`                      | Admin, User  |
| GET    | `/api/v1/users`                        | Admin        |
| GET    | `/api/v1/users/{id}`                   | Admin        |
| GET    | `/api/v1/users/roles`                  | Admin        |
| POST   | `/api/v1/users/{id}/roles`             | Admin        |
| DELETE | `/api/v1/users/{id}/roles/{roleName}`  | Admin        |
| GET    | `/api/v1/products`                     | Admin, User  |
| GET    | `/api/v1/products/{id}`                | Admin, User  |
| POST   | `/api/v1/products`                     | Admin        |
| PUT    | `/api/v1/products/{id}`                | Admin        |
| DELETE | `/api/v1/products/{id}`                | Admin        |

Every response, including errors, uses the same envelope (`ApiResponse` / `ApiResponse<T>`):

```json
{ "success": true, "message": "Product retrieved successfully.", "errors": [], "traceId": null, "data": { "id": "..." } }
{ "success": false, "message": "Product with id '...' was not found.", "errors": [], "traceId": "4bf92f3577b34da6a3ce929d0e0e4736" }
```
