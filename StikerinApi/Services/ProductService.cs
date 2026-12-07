using StikerinApi.Extensions;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Interfaces.Services;
using StikerinApi.Logging;
using StikerinApi.Mappers;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Entities;
using StikerinApi.Models.Exceptions;
using StikerinApi.Models.Payloads.Products;
using StikerinApi.Models.Responses.Products;

namespace StikerinApi.Services;

/// <summary>
/// Product business logic: normalization, uniqueness rules, timestamps and not-found handling.
/// </summary>
public class ProductService : IProductService
{
    private readonly IProductRepository _productRepository;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ProductService> _logger;

    public ProductService(
        IProductRepository productRepository,
        TimeProvider timeProvider,
        ILogger<ProductService> logger)
    {
        _productRepository = productRepository;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        IReadOnlyList<Product> products = await _productRepository.GetAllAsync(cancellationToken);

        methodLog.LogCount(nameof(products), products);
        methodLog.LogSuccess();

        return ProductMapper.ToResponseList(products);
    }

    public async Task<ProductResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);

        Product product = await GetExistingProductAsync(id, cancellationToken);

        methodLog.LogSuccess();

        return ProductMapper.ToResponse(product);
    }

    public async Task<ProductResponse> CreateAsync(CreateProductPayload payload, Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        Product product = ProductMapper.ToEntity(payload);
        product.Name = product.Name.Trim();
        product.Id = Guid.CreateVersion7();
        product.CreatedById = currentUserId;
        product.UtcCreatedDate = _timeProvider.GetUtcNow().UtcDateTime;

        await EnsureNameIsUniqueAsync(product.Name, product.Id, cancellationToken);

        Product createdProduct = await _productRepository.CreateAsync(product, cancellationToken);

        _logger.LogInformation("Product {ProductId} created", createdProduct.Id);
        methodLog.LogSuccess();

        return ProductMapper.ToResponse(createdProduct);
    }

    public async Task<ProductResponse> UpdateAsync(Guid id, UpdateProductPayload payload, Guid currentUserId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);
        methodLog.LogParameter(nameof(currentUserId), currentUserId);

        Product product = ProductMapper.ToEntity(id, payload);
        product.Name = product.Name.Trim();
        product.UpdatedById = currentUserId;
        product.UtcUpdatedDate = _timeProvider.GetUtcNow().UtcDateTime;

        await EnsureNameIsUniqueAsync(product.Name, product.Id, cancellationToken);

        Product? updatedProduct = await _productRepository.UpdateAsync(product, cancellationToken);

        if (updatedProduct is null)
        {
            throw new NotFoundException(string.Format(ErrorMessages.Products.NotFound, id));
        }

        _logger.LogInformation("Product {ProductId} updated", updatedProduct.Id);
        methodLog.LogSuccess();

        return ProductMapper.ToResponse(updatedProduct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);

        int deletedRows = await _productRepository.DeleteAsync(id, cancellationToken);

        if (deletedRows == 0)
        {
            throw new NotFoundException(string.Format(ErrorMessages.Products.NotFound, id));
        }

        _logger.LogInformation("Product {ProductId} deleted", id);
        methodLog.LogSuccess();
    }

    private async Task<Product> GetExistingProductAsync(Guid id, CancellationToken cancellationToken)
    {
        Product? product = await _productRepository.GetByIdAsync(id, cancellationToken);

        if (product is null)
        {
            throw new NotFoundException(string.Format(ErrorMessages.Products.NotFound, id));
        }

        return product;
    }

    private async Task EnsureNameIsUniqueAsync(string name, Guid currentProductId, CancellationToken cancellationToken)
    {
        Product? existingProduct = await _productRepository.GetByNameAsync(name, cancellationToken);

        bool isUsedByAnotherProduct = existingProduct is not null && existingProduct.Id != currentProductId;

        if (isUsedByAnotherProduct)
        {
            throw new ConflictException(string.Format(ErrorMessages.Products.NameAlreadyExists, name));
        }
    }
}
