# CLAUDE.md

The full rules for this repository are in AGENTS.md and imported below. They are mandatory.

@AGENTS.md

## Non-negotiables (quick reference)

1. **Layers**: Controller (endpoints only) → Service (all business logic) → Repository (Dapper + stored procedures only).
2. **Controllers** inherit `BaseController`. Every action is `try { ... } catch (Exception exception) { return HandleException(exception); }`. **Never use `=>` in controllers.**
3. **Block bodies `{ }` everywhere.** No expression-bodied members. Readability wins over compact code.
   **No primary constructors.** Always use a standard constructor that assigns `private readonly` fields (`_camelCase`).
4. **No hardcoded strings.** Everything goes in `Models/Constants` (messages, SP names, roles). There are three exceptions:
   - **Database parameter names** are written inline as `p_` + the snake_case column name, e.g. `parameters.Add("p_utc_created_date", ...)`. Never drop the `p_` prefix in SQL functions. Without it, `WHERE id = id` matches every row.
   - **Routes** are written inline, in controller attributes (`[Route("api/v1/products")]`) and in `Program.cs` mappings (`"/health"`).
   - **Log message templates** may be written inline, e.g. `_logger.LogInformation("Order {OrderId} shipped", order.Id)`. Use named placeholders and never `$"..."`.
5. **Database**: Dapper with `CommandType.StoredProcedure`, `DynamicParameters` with an explicit `DbType`, SP names from `StoredProcedures.cs`. No EF Core.
6. **Auth**: Authentik issues the tokens; the API only validates them. Never add login, password or token-issuing code. User logic lives in `UserService`, and `User.GetUserId()` is the local `users.id`, not the `sub` claim.
7. **Authorization**: RBAC only, `[Authorize(Roles = Roles.X)]`, with roles from the token's `roles` claim. No permission or claims policies.
8. **Configuration**: `IOptions<T>` only. Never use `IConfiguration` directly. **No secrets in `appsettings*.json`**: use user secrets in Development and environment variables elsewhere.
9. **DI**: everything is registered in `Program.cs`, in its *Repositories* and *Services* sections. No `AddXyz()` extension methods.
10. **Models**: requests are `Payloads`, outputs are `Responses` wrapped in `ApiResponse<T>`, database models are `Entities`, and configuration classes are `Options`.
    **Every entity and table has the audit fields** `CreatedById`, `UtcCreatedDate`, `UpdatedById` and `UtcUpdatedDate` (`created_by_id`, `utc_created_date`, `updated_by_id`, `utc_updated_date`). Never use `CreatedAt`/`UpdatedAt`. The controller passes `User.GetUserId()` to the service, and background jobs use `AuditConstants.SystemUserId`.
    **Every uuid is UUIDv7**: `Guid.CreateVersion7()` in C# (`Guid.NewGuid()` is banned) and `DEFAULT uuidv7()` on uuid keys in SQL (PostgreSQL 18+).
11. **Mappers**: hand-written static classes, with no mapping libraries and no logic.
12. **Interfaces** go in `Interfaces/Services` or `Interfaces/Repositories`, with the `I` prefix.
13. **Method logging**: every public service and repository method uses `using MethodLogScope methodLog = _logger.BeginMethodLog();` and calls `methodLog.LogSuccess()` before returning. No try/catch for logging: a scope disposed without `LogSuccess()` logs `Finish Error`. Log only non-confidential scalars (`LogParameter`) and counts (`LogCount`), never payloads, list contents or personal data.
14. Before you finish, run `dotnet build`. It must succeed with **0 warnings**.
