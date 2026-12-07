namespace StikerinApi.Models.Constants;

/// <summary>
/// SQL expressions used in EF Core model configuration.
/// </summary>
public static class DatabaseFunctions
{
    /// <summary>
    /// Built-in UUID version 7 generator (PostgreSQL 18+). Used as the default for every uuid primary key.
    /// </summary>
    public const string UuidV7 = "uuidv7()";
}
