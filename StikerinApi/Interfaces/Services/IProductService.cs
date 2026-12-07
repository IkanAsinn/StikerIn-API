using StikerinApi.Models.Payloads.Products;
using StikerinApi.Models.Responses.Products;

namespace StikerinApi.Interfaces.Services;

public interface IProductService
{
    Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<ProductResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>currentUserId is the user performing the action; it is written to the audit fields.</summary>
    Task<ProductResponse> CreateAsync(CreateProductPayload payload, Guid currentUserId, CancellationToken cancellationToken);

    /// <summary>currentUserId is the user performing the action; it is written to the audit fields.</summary>
    Task<ProductResponse> UpdateAsync(Guid id, UpdateProductPayload payload, Guid currentUserId, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
