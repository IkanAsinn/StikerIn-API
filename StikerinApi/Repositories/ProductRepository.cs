using System.Data;
using Dapper;
using StikerinApi.Extensions;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Logging;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Entities;
using Npgsql;

namespace StikerinApi.Repositories;

/// <summary>
/// Product data access through Dapper and stored procedures only.
/// Business rules belong in ProductService, never here.
/// </summary>
public class ProductRepository : IProductRepository
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<ProductRepository> _logger;

    public ProductRepository(NpgsqlDataSource dataSource, ILogger<ProductRepository> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    public async Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Products.GetAll,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        IEnumerable<Product> rows = await connection.QueryAsync<Product>(command);
        List<Product> products = rows.ToList();

        methodLog.LogCount(nameof(products), products);
        methodLog.LogSuccess();

        return products;
    }

    public async Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", id, DbType.Guid);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Products.GetById,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        Product? product = await connection.QuerySingleOrDefaultAsync<Product>(command);

        bool isFound = product is not null;
        methodLog.LogParameter(nameof(isFound), isFound);
        methodLog.LogSuccess();

        return product;
    }

    public async Task<Product?> GetByNameAsync(string name, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(name), name);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_name", name, DbType.String);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Products.GetByName,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        Product? product = await connection.QuerySingleOrDefaultAsync<Product>(command);

        bool isFound = product is not null;
        methodLog.LogParameter(nameof(isFound), isFound);
        methodLog.LogSuccess();

        return product;
    }

    public async Task<Product> CreateAsync(Product product, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(product.Id), product.Id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", product.Id, DbType.Guid);
        parameters.Add("p_name", product.Name, DbType.String);
        parameters.Add("p_description", product.Description, DbType.String);
        parameters.Add("p_price", product.Price, DbType.Decimal);
        parameters.Add("p_created_by_id", product.CreatedById, DbType.Guid);
        parameters.Add("p_utc_created_date", product.UtcCreatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Products.Create,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        Product createdProduct = await connection.QuerySingleAsync<Product>(command);

        methodLog.LogSuccess();

        return createdProduct;
    }

    public async Task<Product?> UpdateAsync(Product product, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(product.Id), product.Id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", product.Id, DbType.Guid);
        parameters.Add("p_name", product.Name, DbType.String);
        parameters.Add("p_description", product.Description, DbType.String);
        parameters.Add("p_price", product.Price, DbType.Decimal);
        parameters.Add("p_updated_by_id", product.UpdatedById, DbType.Guid);
        parameters.Add("p_utc_updated_date", product.UtcUpdatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Products.Update,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        Product? updatedProduct = await connection.QuerySingleOrDefaultAsync<Product>(command);

        bool isFound = updatedProduct is not null;
        methodLog.LogParameter(nameof(isFound), isFound);
        methodLog.LogSuccess();

        return updatedProduct;
    }

    public async Task<int> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", id, DbType.Guid);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Products.Delete,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        int deletedRows = await connection.ExecuteScalarAsync<int>(command);

        methodLog.LogParameter(nameof(deletedRows), deletedRows);
        methodLog.LogSuccess();

        return deletedRows;
    }
}
