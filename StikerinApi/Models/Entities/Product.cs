namespace StikerinApi.Models.Entities;

/// <summary>
/// Maps to the public.products table. Columns are snake_case and matched by Dapper
/// (DefaultTypeMap.MatchNamesWithUnderscores is enabled in Program.cs).
/// </summary>
public class Product : AuditableEntity
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public decimal Price { get; set; }
}
