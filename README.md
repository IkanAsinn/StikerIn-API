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
dotnet user-secrets set "Storage:ServiceUrl" "http://localhost:8333" --project StikerinApi
dotnet user-secrets set "Storage:AccessKey" "<SeaweedFS access key>" --project StikerinApi
dotnet user-secrets set "Storage:SecretKey" "<SeaweedFS secret key>" --project StikerinApi

# 3. Run the API
dotnet run --project StikerinApi
```

- API: http://localhost:5208
- Swagger UI (Development only): http://localhost:5208/swagger. Click **Authorize** and paste an Authentik access token.
- OpenAPI document (Development only): http://localhost:5208/openapi/v1.json
- Health: http://localhost:5208/health
- Telemetry UI: http://localhost:18888
- Sample requests: `StikerinApi/StikerinApi.http`

SeaweedFS is **not** part of `docker-compose.yml`. It runs as its own container (see "SeaweedFS setup").

> The SQL in `StikerinApi/Data/Scripts` runs automatically only the **first** time the Postgres
> container creates its volume. After adding a script, run it by hand or recreate the volume
> (`docker compose down -v && docker compose up -d`). In production, `Data/migrate.sh` does this (see "Deployment").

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
   - Redirect URI (strict): `com.ikanasinn.stikerin:/oauth2redirect`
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

## SeaweedFS setup

SeaweedFS runs as its own container with the S3 gateway on. In production use `deploy/seaweedfs.compose.yml`
(see "Deployment"), which does steps 1 and 2 by itself. To set one up by hand, e.g. with
`weed server -s3 -s3.config=/etc/s3.json`:

1. **Credentials**: give the API one identity in `s3.json`:

   ```json
   { "identities": [ { "name": "stikerin-api",
       "credentials": [ { "accessKey": "<access key>", "secretKey": "<secret key>" } ],
       "actions": [ "Read:stikerin", "Write:stikerin", "List:stikerin" ] } ] }
   ```

2. **Bucket**: create a private bucket named like `Storage:BucketName` (default `stikerin`), e.g. with
   `weed shell` → `s3.bucket.create -name stikerin`. Never allow anonymous access; phones only use
   presigned URLs.
3. **Network**: the API reaches the S3 port (8333) over the internal network (`Storage:ServiceUrl`,
   e.g. `http://seaweedfs:8333`). Phones need a public HTTPS name for the same port, through the same
   reverse proxy as the API (`Storage:PublicServiceUrl`, e.g. `https://s3.example.com`). Presigned URLs
   are signed for that host, so the proxy must pass the `Host` header through unchanged.

### Upload flow (phone)

1. `POST /api/v1/files/upload-url` with `kind`, `sizeBytes` and the `sha256` of the bytes.
   - `alreadyUploaded: true`: this user already has these bytes. Use `file.id`, skip to step 4.
   - Otherwise PUT the raw bytes to `uploadUrl` before `utcUploadUrlExpiryDate` (15 minutes). The
     `Content-Length` header is part of the signature: the storage refuses a body of any other size.
2. `POST /api/v1/files/{id}/confirm`. The server checks the object's size in the bucket, copies it to its
   final key and only then counts it in the quota. A size different from the declared one is rejected
   and the object deleted; ask for a new upload URL with the right size.
3. If the quota is full, step 1 or 2 answers **413**. A pending upload counts against the quota while its
   URL is valid, so many unconfirmed uploads cannot add up to more than the quota.
4. Save the pack. Every file it points to (`trayFileId`, `sourceFileId`, `maskFileId`, and `fileId` /
   `maskFileId` inside image layers) must be a **confirmed** file of the same user, or the pack is refused.

To restore, call `GET /api/v1/files/{id}/download-url` for each file and GET the returned URL.

Limits per kind: `source` 50 MB, `layer_image` 20 MB, `font` 10 MB, `mask` 5 MB, `tray` 1 MB. A file must
also fit the limit of every place a pack uses it (a 2 MB file cannot be a tray), and reusing a file under
another kind needs it to fit that kind.
The `sha256` is not recomputed by the server: it only lets a user skip uploading their own bytes twice.

**Object keys.** Phones upload to `uploads/<userId>/<fileId>`, the only keys an upload URL is ever signed
for. Confirm copies the object to `u/<userId>/<fileId>/<uuidv7>`, a new key per confirm, so the bytes of a
confirmed file can never change, even with an upload URL that is still valid. Upload keys are queued for
deletion once their URL has expired (see "File cleanup").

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
| `Storage`       | `StorageOptions`       | `ServiceUrl`, `PublicServiceUrl` (unset = `ServiceUrl`), `BucketName`, `AccessKey`, `SecretKey`, `Region`, `PresignedUrlExpiryMinutes` |
| `Cleanup`       | `CleanupOptions`       | `Enabled`, `IntervalMinutes` (60), `PendingFileHours` (24), `UnreferencedFileHours` (24), `BatchSize` (500) |
| `RateLimit`     | `RateLimitOptions`     | `PermitLimit` requests per `WindowSeconds` (300 per 60), per user |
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
| `Storage:ServiceUrl`         | yes      |
| `Storage:PublicServiceUrl`   | in production (the public HTTPS name of SeaweedFS's S3 port) |
| `Storage:AccessKey`          | yes      |
| `Storage:SecretKey`          | yes      |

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
Storage__ServiceUrl="http://seaweedfs:8333"
Storage__PublicServiceUrl="https://s3.example.com"
Storage__AccessKey="<access key>"
Storage__SecretKey="<secret key>"
OpenTelemetry__Endpoint="http://otel-collector:4317"
```

## Deployment (Dokploy)

GitHub Actions builds the image, pushes it to GHCR and tells Dokploy which image to run. Dokploy never
builds anything.

`.github/workflows/build-deploy.yml` runs on every push to `main`, or manually:

1. **verify**: `dotnet build -warnaserror`. Any warning fails the pipeline.
2. **build**: builds the `Dockerfile` for `linux/arm64` and pushes `ghcr.io/<owner>/<repo>:<sha>` and `:latest`.
3. **deploy**: runs the migration service and waits for it (see "Database" below; if it fails, nothing is
   deployed), then pins the Dokploy application to the `:<sha>` image (`application.saveDockerProvider`) and
   triggers `application.deploy`. To roll back, re-run an older workflow.

On a pull request only **verify** runs: nothing is pushed to GHCR or deployed.

### One-time setup

**GitHub → Settings → Secrets and variables → Actions**

| Kind     | Name                     | Value                                                           |
|----------|--------------------------|-----------------------------------------------------------------|
| Variable | `DOKPLOY_URL`            | e.g. `https://dokploy.example.com`                              |
| Variable | `DOKPLOY_APPLICATION_ID` | The Dokploy application id                                      |
| Variable | `DOKPLOY_MIGRATION_COMPOSE_ID` | The id of the migration Compose service in Dokploy        |
| Secret   | `DOKPLOY_API_KEY`        | Dokploy API key                                                 |
| Secret   | `GHCR_USER` *(optional)* | GitHub user that can read the package                           |
| Secret   | `GHCR_TOKEN` *(optional)*| PAT with `read:packages`. Without these, the GHCR package must be public. |

**Dokploy application → Environment**: these are the production values. User secrets apply to Development only.

```bash
Database__ConnectionString=Host=...;Port=5432;Database=...;Username=...;Password=...
Auth__Authority=https://<auth-domain>/application/o/stikerin/
Auth__Audience=<client id>
Storage__ServiceUrl=http://<seaweedfs container>:8333
Storage__PublicServiceUrl=https://<public s3 domain>
Storage__AccessKey=<access key>
Storage__SecretKey=<secret key>
OpenTelemetry__Endpoint=http://<otel-collector>:4317
```

**Dokploy application → Domains**: route the domain to container port **8080**.

**Database**: PostgreSQL **18+** (for `uuidv7()`). `StikerinApi/Data/migrate.sh` runs the scripts in
`StikerinApi/Data/Scripts` that the database does not have yet, in order, and records them in
`public.schema_migrations`. The workflow runs it before every deploy, through a migration service in Dokploy.
The database needs no public port: add a Dokploy **Compose** service in the same project with

- Git provider: this repository's URL, branch `main`, compose path `deploy/migrate.compose.yml`
- Environment: `PGHOST=<internal host of the database>` and `PGPASSWORD=<password>`

and put its id in `DOKPLOY_MIGRATION_COMPOSE_ID`. Pressing **Deploy** on it runs it by hand. If a script fails,
the deployment fails, nothing of that script is kept, and its error is in the logs of the `stikerin-migrate`
container.

A database whose scripts were applied by hand (or by the Postgres container of `docker-compose.yml`) has no
records, and the migration refuses to touch it. Set `MIGRATE_BASELINE` to the number of the last script it
already has, e.g. `010`, to record those as applied first.
`010_upload_and_cleanup_hardening.sql` changes the sync cursor and the confirm step, so run it right before
deploying the version that needs it; the previous version cannot sync against it.

**SeaweedFS**: add another **Compose** service with compose path `deploy/seaweedfs.compose.yml` and the
environment variables `S3_ACCESS_KEY` and `S3_SECRET_KEY` (long random letters and digits, the same values as
the API's `Storage__AccessKey` / `Storage__SecretKey`). It creates the private `stikerin` bucket.

- `Storage__ServiceUrl=http://stikerin-seaweedfs:8333`
- `Storage__PublicServiceUrl`: route a domain to service `stikerin-seaweedfs`, port **8333**
- Data is in the Docker volume `stikerin-seaweedfs-data`. The service, volume and network names are unique to
  this project, so it can run next to another SeaweedFS on the same server.

The image's `GIT_COMMIT` environment variable and the OpenTelemetry `service.version` attribute both hold
the commit SHA, so traces and logs can be matched to a build.

## Endpoints

| Method | Route                  | Roles       | Purpose                                                        |
|--------|------------------------|-------------|----------------------------------------------------------------|
| GET    | `/api/v1/users/me`     | Admin, User | Current user, roles and remaining quota                        |
| DELETE | `/api/v1/users/me`     | Admin, User | Delete the account: all packs, stickers, file rows and objects |
| GET    | `/api/v1/packs?since=` | Admin, User | Packs changed since `since` (tombstones included), plus `nextSince` |
| GET    | `/api/v1/packs/{id}`   | Admin, User | One live pack with its stickers                                |
| POST   | `/api/v1/packs`        | Admin, User | Back up a new pack (id generated on the phone)                 |
| PUT    | `/api/v1/packs/{id}`   | Admin, User | Replace a pack and its whole sticker list, with `baseVersion`  |
| DELETE | `/api/v1/packs/{id}`   | Admin, User | Soft delete (kept as a tombstone for other devices)            |
| POST   | `/api/v1/files/upload-url`        | Admin, User | Register a file, get a presigned PUT URL (or `alreadyUploaded`) |
| POST   | `/api/v1/files/{id}/confirm`      | Admin, User | Check the uploaded object and count it in the quota  |
| GET    | `/api/v1/files/{id}/download-url` | Admin, User | Presigned GET URL of a confirmed file, for restore   |

### Pack sync rules

- **Ids** of packs, stickers and layers are UUIDv7, generated on the phone; any other version is refused with
  **400**. A sticker moved to another pack gets a new id. Every layer is a JSON object with an `id`, unique
  within its sticker.
- **Create** with `POST`. If the id already exists the answer is **409**; update it with `PUT` instead.
- **Update** with `PUT` and `baseVersion`, the server version the phone last saw. The server saves only if
  it still has that version, and answers with the new version. Otherwise **409**: fetch the pack with
  `GET /api/v1/packs/{id}`, keep the server copy, and save the local one as a new pack marked "(konflik)".
- The sticker list in `PUT` is the **whole** list, in order. Stickers left out are removed.
- `layers` (JSON array), `effect` and `sourceOptions` (JSON objects or null) are stored as the app sends them.
  Files inside `layers` are referenced by `fileId` / `maskFileId` (image layers) and `fontFileId` (an imported
  font of a text layer); they are checked like the other file references and kept by the cleanup.
  `sourceOptions` holds how the app reads the source, e.g. `{"fps":15,"crop":{"zoom":1,"offsetX":0,"offsetY":0}}`
  for a GIF or video.
- **Sync**: call `GET /api/v1/packs` without `since` on a new phone, then always pass the `nextSince` of the
  previous answer. `nextSince` is an opaque string (a per-user change number): store it as it is and never
  build one on the phone. Every pack save takes the user's next change number in its transaction, and a
  user's saves commit in that order, so a cursor never skips a change. A pack and its stickers are read in
  one snapshot. A cursor the server does not recognise (e.g. a time from an older version) returns every
  live pack, like a first sync. A pack with `utcDeletedDate` was deleted on another device.
- **Validation** follows WhatsApp: at most 30 stickers and 3 emojis per sticker, and a pack is either
  animated (gif/video stickers with `trimStartMs` < `trimEndMs`) or static (image stickers, no trim).
- Every sticker needs a `sourceFileId`. All referenced files must be confirmed files of the same user
  (see "Upload flow").
- **Deleted packs are kept forever** as tombstones (id, version, `utcDeletedDate`), so a phone that was
  offline for months still learns about the delete. No job purges them. Their stickers are removed and the
  tray reference is cleared at delete time, so their files become unreferenced.

### File cleanup

`FileCleanupWorker` runs `FileCleanupService` at startup and then every `Cleanup:IntervalMinutes`:

- a **pending** file not touched for `Cleanup:PendingFileHours` is removed (the upload was abandoned);
- a **confirmed** file that no pack tray, sticker source/mask or layer (`fileId` / `maskFileId`) points to,
  and that was not touched for `Cleanup:UnreferencedFileHours`, is removed and its bytes go back to the quota.

"Touched" is the row's last create or update. Asking for an upload URL for bytes the server already has
touches the file, so a phone that is about to reuse it gets a fresh grace period. A pack save locks and
touches every file it points to inside its transaction, so the cleanup either waits for the save and keeps
the file, or removes it first and the save answers **400** (file not available).

Objects are never deleted directly with their row. Deleting a row queues its object in
`public.storage_deletions` in the same transaction; each run then deletes the due objects: objects of
removed files, upload keys whose URL has expired, and the objects of deleted accounts. A delete that fails
stays queued (with `attempt_count`) and is retried on the next run, and one failure never stops the rest of
the run. Set `Cleanup:Enabled=false` on all but one instance if you scale out.

### Account deletion

`DELETE /api/v1/users/me` deletes the user row; packs, stickers and file rows go with it (`ON DELETE CASCADE`).
Then every object under `u/<userId>/` and `uploads/<userId>/` is deleted from the bucket, even if the phone
hangs up. The same transaction that deletes the rows queues a second sweep of both prefixes for after every
upload URL of the account has expired, so neither a storage failure nor a late upload leaves objects behind. Signing in again later creates a new, empty
account. The Authentik account itself is not touched.

### Rate limiting

A fixed window of `RateLimit:PermitLimit` requests per `RateLimit:WindowSeconds`, counted per signed-in user
(`sub`) and per client IP address for anonymous requests. Over the limit the answer is **429** with a
`Retry-After` header and the usual envelope. `/health` is never limited. Presigned uploads and downloads go
straight to SeaweedFS and are not counted. Behind the reverse proxy the client IP is the last entry of
`X-Forwarded-For` (the one the proxy appends), so a client cannot pick its own bucket by sending that header.

Every response, including errors, uses the same envelope (`ApiResponse` / `ApiResponse<T>`):

```json
{ "success": true, "message": "Current user retrieved successfully.", "errors": [], "traceId": null, "data": { "id": "..." } }
{ "success": false, "message": "You are not authorized to access this resource.", "errors": [], "traceId": "4bf92f3577b34da6a3ce929d0e0e4736" }
```
