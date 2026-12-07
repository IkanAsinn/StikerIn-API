namespace StikerinApi.Models.Responses.Products;

public class ProductResponse
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public decimal Price { get; set; }

    public Guid CreatedById { get; set; }

    public DateTime UtcCreatedDate { get; set; }

    public Guid? UpdatedById { get; set; }

    public DateTime? UtcUpdatedDate { get; set; }
}
