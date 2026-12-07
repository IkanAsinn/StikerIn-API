using StikerinApi.Models.Entities;

namespace StikerinApi.Interfaces.Repositories;

/// <summary>
/// Data access for products. Only stored procedure calls — no business logic.
/// </summary>
public interface IProductRepository
{
    Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken);

    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Product?> GetByNameAsync(string name, CancellationToken cancellationToken);

    Task<Product> CreateAsync(Product product, CancellationToken cancellationToken);

    Task<Product?> UpdateAsync(Product product, CancellationToken cancellationToken);

    /// <returns>The number of deleted rows.</returns>
    Task<int> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
