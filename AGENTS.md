# AGENTS.md

Rules for AI coding agents (and humans) working in this repository. **These rules are mandatory.**
If a request conflicts with a rule, point out the conflict before you write code.

## Stack

- .NET 10 Web API, controllers (MVC-style), C# with nullable reference types
- PostgreSQL 18+ (required for the built-in `uuidv7()`)
- Dapper + stored procedures for **all** data (no EF Core)
- Authentik (OpenID Connect) signs users in and issues the access tokens. The API only validates them
  (JWT bearer) and applies role-based authorization (RBAC). It stores no passwords and issues no tokens.
- SeaweedFS (S3 API) for files. It runs as its own container, not in this repository's `docker-compose.yml`.
- OpenTelemetry traces, metrics and logs, exported over OTLP

## Project structure

```
StikerinApi/
├── Controllers/            Endpoints only. Every controller inherits BaseController.
├── Interfaces/
│   ├── Services/           I*Service interfaces
│   └── Repositories/       I*Repository interfaces
├── Services/               Business logic. UserService holds ALL user logic.
├── Repositories/           Database calls only (Dapper + stored procedures).
├── Extensions/             Extension methods, only the ones actually needed.
├── Helpers/                Small static helpers reused across several files.
├── Logging/                MethodLogScope: the standard Start/Param/Success/Error/Finish method log.
├── Mappers/                Hand-written static mapping classes (no mapping libraries).
├── Middlewares/            ASP.NET Core middlewares.
├── Workers/                Background services (BackgroundService). They only schedule; rules live in services.
├── Models/
│   ├── Constants/          All hardcoded strings (messages, SP names, roles, ...).
│   ├── Exceptions/         AppException and its subclasses.
│   ├── Payloads/           Request models (data coming into the API), grouped by feature.
│   ├── Responses/          Response models (data returned by the API), grouped by feature.
│   ├── Options/            Strongly typed configuration classes (IOptions<T>).
│   └── Entities/           Database models (Dapper rows).
├── Data/
│   └── Scripts/            SQL for tables and stored procedures (numbered, run in order)
└── Program.cs              All DI registration and the HTTP pipeline.
```

Request flow: `Controller → IService → Service → IRepository → Repository → stored procedure`.

## Rules

### 1. Controllers

- Controllers contain endpoints and nothing else. **No business logic and no data access.**
- Every controller **must inherit `BaseController`**.
- Every action **must** use this shape. Catch the exception and pass it to `HandleException`:

  ```csharp
  [HttpGet("{id:guid}")]
  public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
  {
      try
      {
          ProductResponse product = await _productService.GetByIdAsync(id, cancellationToken);

          return OkResponse(product, ResponseMessages.Products.RetrievedOne);
      }
      catch (Exception exception)
      {
          return HandleException(exception);
      }
  }
  ```

- Return results only through the `BaseController` helpers: `OkResponse`, `CreatedResponse` or `HandleException`.
- **Never use `=>` in a controller.** That covers expression-bodied members, lambdas and LINQ lambdas. Always use `{ }` blocks.
- Write routes as string literals directly in the attributes, e.g. `[Route("api/v1/products")]` and `[HttpGet("{id:guid}")]`. Use the `api/v1/<plural-resource>` prefix with lowercase, kebab-case segments. Routes mapped in `Program.cs` (e.g. `app.MapHealthChecks("/health")`) are written inline too.
- Take a `CancellationToken` parameter on actions that reach the database through repositories, and pass it down.

### 2. Services

- **All business logic lives in services.** This includes validation rules beyond DataAnnotations, uniqueness checks, timestamps, id generation and not-found handling.
- Services throw the exceptions in `Models/Exceptions`: `NotFoundException`, `ConflictException`, `BadRequestException`, `UnauthorizedException` and `ForbiddenException`. Never return error codes or null to signal an error.
- Services return **Response** models, never entities.
- Use `TimeProvider` for the current time. Never use `DateTime.UtcNow` directly.
- **`UserService` holds all user logic**, including linking the token's `sub` claim to a local user. The API never creates tokens, stores passwords or manages roles; those live in Authentik.

### 3. Repositories

- Repositories make database calls and nothing else. **No business logic** and no exceptions for business cases. Return `null`, an empty list or affected rows.
- Use **Dapper** and **stored procedures only**. No inline SQL and no EF Core. The one exception is `DatabaseScriptRepository`, which creates the stored procedures.
- Take stored procedure names from `Models/Constants/StoredProcedures.cs`.
- **Parameter names are written as string literals** at the `parameters.Add(...)` call, e.g. `"p_id"` or `"p_utc_created_date"`. This is the only exception to the no-hardcoded-strings rule (rule 7). They must match the `p_` parameter names in the SQL script exactly.
- Always pass parameters with `DynamicParameters` and give an explicit `DbType`:

  ```csharp
  DynamicParameters parameters = new DynamicParameters();
  parameters.Add("p_id", id, DbType.Guid);

  await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

  CommandDefinition command = new CommandDefinition(
      commandText: StoredProcedures.Products.GetById,
      parameters: parameters,
      commandType: CommandType.StoredProcedure,
      cancellationToken: cancellationToken);

  Product? product = await connection.QuerySingleOrDefaultAsync<Product>(command);
  ```

- Inject `NpgsqlDataSource` to get connections.
- Repositories read and write **Entities** only.

### 4. Stored procedures (PostgreSQL)

- PostgreSQL procedures cannot return result sets, so "stored procedures" here are **functions**. They are called through Npgsql's stored procedure compatibility mode, which is enabled at the top of `Program.cs`.
- Name them `public.sp_<table>_<action>`. Use snake_case columns.
- Name parameters `p_` + the snake_case column name: `p_id`, `p_name`, `p_utc_created_date`. The `p_` prefix is PostgreSQL's equivalent of SQL Server's `@`; PostgreSQL does not allow `@` in names.
- **Never drop the `p_` prefix.** Inside a SQL function a column name wins over a parameter with the same name, so an unprefixed `WHERE id = id` compares the column with itself and matches **every row**.
- Add new SQL as a new numbered script in `Data/Scripts/` (`003_...sql`). Never edit a script that has already shipped. Use `CREATE OR REPLACE` in a new script instead.
- Snake_case columns map to PascalCase properties automatically, because `DefaultTypeMap.MatchNamesWithUnderscores` is set.

### 5. Models

- **Entities** (`Models/Entities`): every database-related model. Plain properties only.
- **Every entity, and its table, must have the four audit fields.** No exceptions:

  | Property         | Column             | Type                                | Set by                   |
  |------------------|--------------------|-------------------------------------|--------------------------|
  | `CreatedById`    | `created_by_id`    | `Guid` / `uuid NOT NULL`            | service, on create       |
  | `UtcCreatedDate` | `utc_created_date` | `DateTime` / `timestamptz NOT NULL` | service, on create       |
  | `UpdatedById`    | `updated_by_id`    | `Guid?` / `uuid NULL`               | service, on every update |
  | `UtcUpdatedDate` | `utc_updated_date` | `DateTime?` / `timestamptz NULL`    | service, on every update |

  The `_id` suffix marks a column that holds a uuid reference to another row, here the user.

  - Entities inherit `AuditableEntity`.
  - Dates are always UTC from `TimeProvider`, and the property names start with `Utc`. Never name them `CreatedAt`/`UpdatedAt`.
  - `CreatedById`/`UpdatedById` hold the acting user's id. The controller passes `User.GetUserId()` to the service as `currentUserId`. Operations with no user, such as background jobs, use `AuditConstants.SystemUserId`. A user's own row in `public.users` is created by that user on first sign-in, so its `created_by_id` is its own id.
  - Update stored procedures set only `updated_by_id`/`utc_updated_date` and never change `created_by_id`/`utc_created_date`.
  - Response models expose all four fields.
- **Every uuid is UUIDv7.** No exceptions:
  - In C#, generate ids with `Guid.CreateVersion7()`, and set the id in the service before saving. **`Guid.NewGuid()` (UUIDv4) is banned.** `BannedSymbols.txt` reports it as warning RS0030, which breaks the zero-warnings rule.
  - In SQL, every uuid primary key has `DEFAULT uuidv7()`, e.g. `id uuid PRIMARY KEY DEFAULT uuidv7()`. Never use `gen_random_uuid()`.
- **Payloads** (`Models/Payloads/<Feature>`): request bodies, named `<Action><Feature>Payload`. Validate them with DataAnnotations, using `ValidationMessages` and `ValidationLimits` constants.
- **Responses** (`Models/Responses/<Feature>`): returned data, named `<Feature>Response`. **Every endpoint returns `ApiResponse` or `ApiResponse<T>`**, including errors, 401 and 403 responses, and validation failures.
- **Options** (`Models/Options`): one class per configuration section. Section names go in `ConfigurationSections`.
- **Exceptions** (`Models/Exceptions`): derive from `AppException` with the right HTTP status code.
- **Constants** (`Models/Constants`): see rule 7.

### 6. Mappers

- Write static classes in `Mappers/`, named `<Feature>Mapper`, with methods such as `ToEntity`, `ToResponse` and `ToResponseList`.
- **No third-party mapping libraries** such as AutoMapper or Mapster.
- Mappers only copy properties. Keep logic out of them, apart from trivial null-coalescing when it is truly needed. Set ids, timestamps and normalization in the service after mapping.

### 7. Constants: no hardcoded strings

- **Every string literal goes in `Models/Constants`.** That includes response messages, error messages, validation messages, stored procedure names, role names, header names, claim types, config section names and schema names.
- Messages with placeholders use `{0}` and are formatted with `string.Format(...)`. Log templates use named placeholders such as `{ProductId}`.
- Group related constants in nested static classes, e.g. `ErrorMessages.Products.NotFound`.
- Exceptions to this rule:
  - **Database parameter names** (`DynamicParameters.Add("p_id", ...)`) are hardcoded at the call site. Stored procedure *names* still go in `StoredProcedures.cs`.
  - **Routes** are hardcoded where they are declared: controller attributes (`[Route("api/v1/products")]`, `[HttpGet("{id:guid}")]`) and endpoint mappings in `Program.cs` (`"/health"`, `"swagger"`). There is no route constants class.
  - **Log message templates** may be written inline at the `_logger.LogXxx(...)` call, e.g. `_logger.LogInformation("Order {OrderId} shipped", order.Id)`. Always use named placeholders and never string interpolation (`$"..."`), so the values stay structured. There is no log message constants class.
  - `appsettings*.json`, SQL scripts and `string.Empty`.

### 8. Configuration

- Use **`IOptions<T>`** (or `IOptionsMonitor<T>` / `IOptionsSnapshot<T>`). **Never inject or read `IConfiguration` directly**, and that includes `Program.cs`.
- Register options in `Program.cs` with `AddOptions<T>().BindConfiguration(section).ValidateDataAnnotations().ValidateOnStart()`.
- When a framework option needs config values, configure it through options:
  `AddOptions<TFrameworkOptions>().Configure<IOptions<TMyOptions>>((target, source) => { ... })`.
- **Never put secrets in `appsettings*.json`**, including `appsettings.Development.json`. Secrets are passwords, connection strings, signing keys and API keys. Leave the key empty in `appsettings.json` and mark the option `[Required]` so a missing secret fails at startup.
  - **Development** uses **user secrets** (the project has a `UserSecretsId`): `dotnet user-secrets set "Section:Key" "value" --project StikerinApi`.
  - **Other environments** use environment variables (`Section__Key`) or the platform's secret store.
  - When you add a new secret, document it in the "Secrets" table in `README.md`.

### 9. Dependency injection

- **All DI registration happens in `Program.cs`.** Do not add `AddXyz()` service-collection extension methods.
- Keep `Program.cs` grouped in this order, with the existing section comments: global data access settings, Options, Database, File storage, Authentication & Authorization, Rate limiting, OpenTelemetry, API, **Repositories**, **Services**, **Workers**, HTTP pipeline.
- Register repositories and services as `AddScoped<IInterface, Implementation>()` in their own section.

### 10. Interfaces

- All interfaces go in `Interfaces/Services` or `Interfaces/Repositories`. Names start with `I`.
- Every service and repository has an interface, and consumers depend on the interface.

### 11. Authentication and authorization (RBAC)

- Authentication is JWT bearer. Tokens are issued by **Authentik**; the API validates them against
  `AuthOptions.Authority` (signing keys from the OpenID Connect discovery document) and `AuthOptions.Audience`.
  **Never add login, registration, password or token-issuing endpoints.**
- Authorization is **role based only**: `[Authorize(Roles = Roles.Admin)]` or `[Authorize(Roles = Roles.AdminOrUser)]`.
- Roles come from the token's `roles` claim, written by the `stikerin-roles` scope mapping in Authentik
  (see README.md). The API does not store roles.
- **Do not add permission-based or claims-based policies.** Do not add custom `IAuthorizationHandler`s for permissions.
- Define new roles in `Models/Constants/Roles.cs`, and hand them out in the Authentik scope mapping.
- `CurrentUserMiddleware` runs after authorization. It links the `sub` claim to a row in `public.users`
  (creating it on first sign-in) and adds the local id as a claim.
- Read the current user id with `User.GetUserId()` from `ClaimsPrincipalExtensions`. This is the local
  `users.id`, **not** the Authentik `sub`. Use it for every `user_id`, `created_by_id` and `updated_by_id`.

### 12. Extensions and helpers

- **Extensions**: add an extension method only when it is actually used, e.g. `ClaimsPrincipal.GetUserId()` or `HttpContext.GetTraceId()`. Name files `<ExtendedType>Extensions.cs`.
- **Helpers**: small, stateless, static and reused in more than one place, e.g. `JsonHelper`, `ModelStateHelper` or `HttpResponseHelper`. If only one class uses it, make it a private method in that class instead.

### 13. Middlewares

- Put middlewares in `Middlewares/` as convention-based classes with `InvokeAsync(HttpContext)`.
- `ExceptionHandlingMiddleware` is the safety net for exceptions thrown outside controllers. Controller exceptions are handled by `BaseController.HandleException`.

### 13a. Workers

- Background jobs go in `Workers/` as `BackgroundService` classes, registered with `AddHostedService<T>()` in the *Workers* section of `Program.cs`.
- A worker only schedules. It creates a DI scope per run (`IServiceScopeFactory.CreateAsyncScope()`), resolves a service interface and calls it. The rules live in that service.
- A worker catches and logs a failed run so the next run still happens. Audit fields written by a worker use `AuditConstants.SystemUserId`.

### 14. Observability (OTLP)

- Traces, metrics and logs are exported over OTLP. The endpoint is configured in `OpenTelemetryOptions`.
- Use `ILogger<T>` with message templates written inline at the call, using PascalCase named placeholders (`{ProductId}`), never `$"..."`. Do not use `Console.WriteLine`.
- When you add an instrumented library, register its instrumentation in the OpenTelemetry section of `Program.cs`.

#### Standard method logging

**Every public service and repository method** opens a `MethodLogScope` with `_logger.BeginMethodLog()`. The operation name (`ProductService.GetByIdAsync`) comes from the logger category and the calling method, so you never type it.

```csharp
public async Task<ProductResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken)
{
    using MethodLogScope methodLog = _logger.BeginMethodLog();   // >> ProductService.GetByIdAsync Start
    methodLog.LogParameter(nameof(id), id);                       // >> Id: 0193...

    Product product = await GetExistingProductAsync(id, cancellationToken);

    methodLog.LogSuccess();                                       // >> ProductService.GetByIdAsync Success

    return ProductMapper.ToResponse(product);
}                                                                 // >> ProductService.GetByIdAsync Finish Success in 3.21 ms
```

- **No try/catch in services or repositories** just for logging. Call `LogSuccess()` right before every successful return. If the method throws, `LogSuccess()` is never reached and Finish is written as a warning: `>> ProductService.GetByIdAsync Finish Error in 3.21 ms`.
- The exception itself (type, message, stack trace) is logged once, by `BaseController.HandleException` / `ExceptionHandlingMiddleware`. It shares the trace id with the Finish Error line.
- Repositories log their key inputs (ids, a name) and a small result summary: `isFound`, a count or affected rows. They never log the entity.
- While a scope is open, every log in the call (nested repositories, Npgsql, nested services) carries the `code.function.name` attribute. Filter on it in the OTLP backend to follow one operation.
- **Confidential data is never logged.** That covers passwords, tokens, secrets, emails, phone numbers, addresses and other personal data. Log ids, counts, flags and enum values instead.
- **Never log whole payloads, entities or JSON.** `LogParameter` only accepts structs (ids, numbers, dates, enums) and strings, so an object will not compile. Strings are cut off at `LoggingLimits.MaxParameterValueLength`.
- **Collections: log the count only** with `methodLog.LogCount(nameof(products), products)`, which writes `>> Products Count: 12`.
- Private helpers and controllers do not open their own scope. They are already covered by the calling method's scope, and controllers by `HandleException` and tracing.

### 15. Readability over compactness

- Use **block bodies `{ }` everywhere.** Expression-bodied members (`=>`) are not allowed, and `.editorconfig` enforces this as a build warning. Lambdas are fine outside controllers, e.g. in LINQ in services or in Program.cs configuration.
- Prefer explicit types over `var`.
- Use one type per file, with the file named after the type and file-scoped namespaces.
- Always use braces for `if`, `foreach` and similar statements, even single-line ones.
- Use descriptive names (`createdProduct`, not `p`). Put intermediate values in well-named locals instead of chaining clever expressions.
- Use early returns or guard clauses instead of deep nesting.
- Private fields are `_camelCase`, and async methods end with `Async`.
- **Never use primary constructors** (`public class ProductService(IProductRepository repository)`). This applies to every class, including controllers, services, repositories and middlewares. Always declare `private readonly` fields and assign them in a standard constructor:

  ```csharp
  public class ProductService : IProductService
  {
      private readonly IProductRepository _productRepository;
      private readonly ILogger<ProductService> _logger;

      public ProductService(IProductRepository productRepository, ILogger<ProductService> logger)
      {
          _productRepository = productRepository;
          _logger = logger;
      }
  }
  ```

  Primary constructor parameters are mutable and visible across the whole class, and they hide the dependencies the class keeps. Explicit `readonly` fields make the class's dependencies obvious and immutable.

## Recipe: adding a new feature (e.g. `Orders`)

1. **SQL**: add `Data/Scripts/00N_create_orders.sql` with the table and `sp_orders_*` functions.
2. **Constants**: add `StoredProcedures.Orders`, `ResponseMessages.Orders`, `ErrorMessages.Orders` (log messages can be written inline).
3. **Entity**: add `Models/Entities/Order.cs`.
4. **Payloads and responses**: add `Models/Payloads/Orders/CreateOrderPayload.cs` and `Models/Responses/Orders/OrderResponse.cs`.
5. **Mapper**: add `Mappers/OrderMapper.cs`.
6. **Repository**: add `Interfaces/Repositories/IOrderRepository.cs` and `Repositories/OrderRepository.cs`. Every public method uses `_logger.BeginMethodLog()` (see *Standard method logging*).
7. **Service**: add `Interfaces/Services/IOrderService.cs` and `Services/OrderService.cs`, with the business rules here. Every public method uses `_logger.BeginMethodLog()`.
8. **Controller**: add `Controllers/OrdersController.cs`, which inherits `BaseController`, uses try/catch with `HandleException` and `[Authorize(Roles = ...)]`.
9. **DI**: register the repository in the *Repositories* section of `Program.cs` and the service in the *Services* section.
10. **Verify**: `dotnet build` must finish with **zero warnings**.

## Commands

```bash
docker compose up -d                                   # PostgreSQL + Aspire dashboard (OTLP)
dotnet run --project StikerinApi                       # run the API
dotnet build StikerinApi.slnx -warnaserror             # same check CI runs; must pass
```

## Deployment

- `.github/workflows/build-deploy.yml` builds the `Dockerfile` (linux/arm64), pushes to GHCR and deploys to Dokploy. See README.md for setup.
- CI runs `dotnet build -warnaserror`, so **any warning blocks the deploy**.
- When you add a configuration secret, add it to the Dokploy environment list in README.md (`Section__Key`).
- When you add a SQL script, it is embedded in the assembly and applied on the next start where `Database:ApplyScriptsOnStartup` is on (production). The previous API version keeps running until the new one is up, so a script must not break it.
- When you add a project or move files, keep the `COPY`/`restore`/`publish` paths in the `Dockerfile` in sync.

## Pre-commit checklist

- [ ] No business logic in controllers or repositories
- [ ] No `=>` in controllers, and no expression-bodied members anywhere
- [ ] No primary constructors; dependencies are `private readonly` fields set in a standard constructor
- [ ] Every controller action has try/catch with `HandleException`
- [ ] Every endpoint returns `ApiResponse`/`ApiResponse<T>` with a Response model
- [ ] No string literals outside `Models/Constants`, apart from database parameter names, routes and log message templates
- [ ] New entities and tables have `CreatedById`, `UtcCreatedDate`, `UpdatedById` and `UtcUpdatedDate`
- [ ] All uuids are v7: `Guid.CreateVersion7()` in C#, `DEFAULT uuidv7()` in SQL, and no `Guid.NewGuid()` or `gen_random_uuid()`
- [ ] No `IConfiguration` injection; options go through `IOptions<T>`
- [ ] Database access goes through Dapper + stored procedures + `DynamicParameters`, with the SP name in `StoredProcedures.cs`
- [ ] User logic is only in `UserService`; no login, password or token-issuing code
- [ ] Every public service and repository method uses `_logger.BeginMethodLog()` and calls `LogSuccess()` before returning (no try/catch for logging), and logs no confidential data, payloads or list contents
- [ ] Only role-based `[Authorize(Roles = ...)]`, no permissions
- [ ] New services and repositories are registered in the right `Program.cs` section
- [ ] `dotnet build` finishes with 0 warnings
