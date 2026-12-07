# StikerinApi

Backup and sync API for **Stikerin**, the Android WhatsApp sticker app. Packs are edited on the phone;
this API only keeps a copy of their metadata so they can be restored on a new phone. Big files (sources,
masks, fonts) go straight from the phone to SeaweedFS through presigned URLs.

Built from [DotNetApi-Template](https://github.com/IkanAsinn/DotNetApi-Template):

- Controllers → Services → Repositories, with all exception handling in `BaseController`
- PostgreSQL **18+** with **Dapper + stored procedures**, and **UUIDv7** for every id
- **Authentik** signs users in (OpenID Connect, PKCE on the phone). The API only validates its JWTs and
  applies **role-based** authorization (RBAC). No passwords or tokens are handled here.
- **OpenTelemetry** traces, metrics and logs exported over **OTLP**
- Strongly typed configuration through `IOptions<T>`

The coding rules are in [AGENTS.md](AGENTS.md). [CLAUDE.md](CLAUDE.md) imports the same rules.

## Getting started

```bash
# 1. Start PostgreSQL and the Aspire dashboard (an OTLP receiver with a UI)
docker compose up -d

# 2. Store the development settings (once per machine, see "Secrets" below)
dotnet user-secrets set "Database:ConnectionString" "Host=localhost;Port=5432;Database=stikerin;Username=postgres;Password=postgres" --project StikerinApi
dotnet user-secrets set "Auth:Authority" "https://<auth-domain>/application/o/stikerin/" --project StikerinApi
dotnet user-secrets set "Auth:Audience" "<client id of the Authentik provider>" --project StikerinApi

# 3. Run the API
dotnet run --project StikerinApi
```

- API: http://localhost:5208
- Swagger UI (Development only): http://localhost:5208/swagger. Click **Authorize** and paste an Authentik access token.
- OpenAPI document (Development only): http://localhost:5208/openapi/v1.json
- Health: http://localhost:5208/health
- Telemetry UI: http://localhost:18888
- Sample requests: `StikerinApi/StikerinApi.http`

SeaweedFS is **not** part of `docker-compose.yml`. It runs as its own container.

> The SQL in `StikerinApi/Data/Scripts` runs automatically only the **first** time the Postgres
> container creates its volume. After adding a script, run it by hand or recreate the volume
> (`docker compose down -v && docker compose up -d`).

## Authentik setup

1. **Scope mapping** (Customization → Property Mappings → Create → Scope Mapping):
   - Name: `Stikerin roles`, Scope name: `stikerin-roles`
   - Expression:

     ```python
     roles = ["User"]
     if ak_is_group_member(request.user, name="Stikerin Admins"):
         roles.append("Admin")
     return {"roles": roles}
     ```

   Every signed-in user gets `User`; members of the `Stikerin Admins` group also get `Admin`.
   Role names must match `Models/Constants/Roles.cs`.
2. **Provider** (Applications → Providers → Create → OAuth2/OpenID Provider):
   - Client type: **Public** (the phone cannot keep a secret; it uses PKCE)
   - Redirect URI (strict): `id.stikerin:/oauth2redirect`
   - Signing key: pick a certificate, so tokens are signed with RS256 and can be checked through the JWKS endpoint
   - Scopes: the defaults (`openid`, `profile`, `email`, `offline_access`) plus `stikerin-roles`
3. **Application**: create one with slug `stikerin` and link it to the provider.
   The issuer is then `https://<auth-domain>/application/o/stikerin/`.
4. Configure the API: `Auth:Authority` = the issuer above, `Auth:Audience` = the provider's **Client ID**.

The phone must ask for the `stikerin-roles` scope. Without the `roles` claim every request gets **403**.

### Getting a token for testing

Sign in from the app, or use any OAuth2 client that supports authorization code + PKCE. For Postman, add
`https://oauth.pstmn.io/v1/callback` as an extra redirect URI on the provider and use Postman's OAuth 2.0
helper with the scopes `openid profile stikerin-roles`. Decode the access token (e.g. on jwt.io) and check
that `aud` is the client id and that `roles` is present.

## Database layout

| Schema   | Owner       | Access                                       |
|----------|-------------|----------------------------------------------|
| `public` | Application | Repositories via Dapper + `sp_*` functions   |

PostgreSQL procedures cannot return result sets, so the "stored procedures" are PostgreSQL **functions**.
Npgsql's `EnableStoredProcedureCompatMode` switch lets Dapper call them with `CommandType.StoredProcedure`.

`public.users` links the token's `sub` claim to a local `id` and holds the storage quota. The row is created
on the user's first request, by `CurrentUserMiddleware`. All other tables refer to `users.id`, never to `sub`.

## Configuration

| Section         | Class                  | Notes                                                       |
|-----------------|------------------------|-------------------------------------------------------------|
| `Database`      | `DatabaseOptions`      | `ConnectionString`                                          |
| `Auth`          | `AuthOptions`          | `Authority` (Authentik issuer), `Audience` (client id), `RequireHttpsMetadata` |
| `Quota`         | `QuotaOptions`         | `DefaultQuotaBytes` for new users (default 200 MB)          |
| `Sync`          | `SyncOptions`          | `CursorOverlapSeconds`: how far `nextSince` is moved back (default 60) |
| `OpenTelemetry` | `OpenTelemetryOptions` | OTLP gRPC `Endpoint` (traces, metrics, logs)                |

## Secrets

Secrets are never stored in `appsettings*.json`. They are left empty there, and options validation
(`ValidateOnStart`) stops the app at startup if one is missing. `Auth:Authority` and `Auth:Audience` are
not secret, but they differ per environment, so they are set the same way.

| Setting                      | Required |
|------------------------------|----------|
| `Database:ConnectionString`  | yes      |
| `Auth:Authority`             | yes      |
| `Auth:Audience`              | yes      |

**Development: user secrets.** The project has a `UserSecretsId`, and ASP.NET Core loads user secrets
automatically when `ASPNETCORE_ENVIRONMENT=Development`. They are stored outside the repository, in
`%APPDATA%\Microsoft\UserSecrets\<id>\secrets.json` on Windows and `~/.microsoft/usersecrets/<id>/secrets.json`
on Linux and macOS.

```bash
dotnet user-secrets list --project StikerinApi
dotnet user-secrets set "Auth:Audience" "<value>" --project StikerinApi
dotnet user-secrets remove "Auth:Audience" --project StikerinApi
```

**Other environments: environment variables** (or your platform's secret store). Use `__` as the section separator:

```bash
Database__ConnectionString="Host=...;Database=...;Username=...;Password=..."
Auth__Authority="https://<auth-domain>/application/o/stikerin/"
Auth__Audience="<client id>"
OpenTelemetry__Endpoint="http://otel-collector:4317"
```

## Deployment (Dokploy)

GitHub Actions builds the image, pushes it to GHCR and tells Dokploy which image to run. Dokploy never
builds anything.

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
Auth__Authority=https://<auth-domain>/application/o/stikerin/
Auth__Audience=<client id>
OpenTelemetry__Endpoint=http://<otel-collector>:4317
```

**Dokploy application → Domains**: route the domain to container port **8080**.

**Database**: PostgreSQL **18+** (for `uuidv7()`). Run the scripts in `StikerinApi/Data/Scripts` in order
on the production database before the first deploy, and again whenever a new script is added.

The image's `GIT_COMMIT` environment variable and the OpenTelemetry `service.version` attribute both hold
the commit SHA, so traces and logs can be matched to a build.

## Endpoints

| Method | Route                  | Roles       | Purpose                                                        |
|--------|------------------------|-------------|----------------------------------------------------------------|
| GET    | `/api/v1/users/me`     | Admin, User | Current user, roles and remaining quota                        |
| GET    | `/api/v1/packs?since=` | Admin, User | Packs changed since `since` (tombstones included), plus `nextSince` |
| GET    | `/api/v1/packs/{id}`   | Admin, User | One live pack with its stickers                                |
| POST   | `/api/v1/packs`        | Admin, User | Back up a new pack (id generated on the phone)                 |
| PUT    | `/api/v1/packs/{id}`   | Admin, User | Replace a pack and its whole sticker list, with `baseVersion`  |
| DELETE | `/api/v1/packs/{id}`   | Admin, User | Soft delete (kept as a tombstone for other devices)            |

### Pack sync rules

- **Ids** of packs and stickers are UUIDv7, generated on the phone. A sticker moved to another pack gets a new id.
- **Create** with `POST`. If the id already exists the answer is **409**; update it with `PUT` instead.
- **Update** with `PUT` and `baseVersion`, the server version the phone last saw. The server saves only if
  it still has that version, and answers with the new version. Otherwise **409**: fetch the pack with
  `GET /api/v1/packs/{id}`, keep the server copy, and save the local one as a new pack marked "(konflik)".
- The sticker list in `PUT` is the **whole** list, in order. Stickers left out are removed.
- `layers` (JSON array) and `effect` (JSON object or null) are stored as the app sends them.
- **Sync**: call `GET /api/v1/packs` without `since` on a new phone, then always pass the `nextSince` of the
  previous answer. Never use the phone's clock. Some packs may come back twice; skip those whose version
  the phone already has. A pack with `utcDeletedDate` was deleted on another device.
- **Validation** follows WhatsApp: at most 30 stickers and 3 emojis per sticker, and a pack is either
  animated (gif/video stickers with `trimStartMs` < `trimEndMs`) or static (image stickers, no trim).
- File ids (`trayFileId`, `sourceFileId`, `maskFileId`) are not checked yet; that comes with the file endpoints.

Every response, including errors, uses the same envelope (`ApiResponse` / `ApiResponse<T>`):

```json
{ "success": true, "message": "Current user retrieved successfully.", "errors": [], "traceId": null, "data": { "id": "..." } }
{ "success": false, "message": "You are not authorized to access this resource.", "errors": [], "traceId": "4bf92f3577b34da6a3ce929d0e0e4736" }
```
