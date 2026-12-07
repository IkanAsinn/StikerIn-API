using StikerinApi.Models.Entities;
using StikerinApi.Models.Payloads.Products;
using StikerinApi.Models.Responses.Products;

namespace StikerinApi.Mappers;

/// <summary>
/// Pure property mapping for products. No business logic here.
/// </summary>
public static class ProductMapper
{
    public static Product ToEntity(CreateProductPayload payload)
    {
        Product product = new Product
        {
            Name = payload.Name,
            Description = payload.Description,
            Price = payload.Price
        };

        return product;
    }

    public static Product ToEntity(Guid id, UpdateProductPayload payload)
    {
        Product product = new Product
        {
            Id = id,
            Name = payload.Name,
            Description = payload.Description,
            Price = payload.Price
        };

        return product;
    }

    public static ProductResponse ToResponse(Product product)
    {
        ProductResponse response = new ProductResponse
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            CreatedById = product.CreatedById,
            UtcCreatedDate = product.UtcCreatedDate,
            UpdatedById = product.UpdatedById,
            UtcUpdatedDate = product.UtcUpdatedDate
        };

        return response;
    }

    public static IReadOnlyList<ProductResponse> ToResponseList(IEnumerable<Product> products)
    {
        List<ProductResponse> responses = new List<ProductResponse>();

        foreach (Product product in products)
        {
            responses.Add(ToResponse(product));
        }

        return responses;
    }
}
