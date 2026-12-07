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
/// The queue of objects to delete from the bucket, through Dapper and stored procedures only.
/// </summary>
public class StorageDeletionRepository : IStorageDeletionRepository
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<StorageDeletionRepository> _logger;

    public StorageDeletionRepository(NpgsqlDataSource dataSource, ILogger<StorageDeletionRepository> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    public async Task<StorageDeletion> EnqueueAsync(StorageDeletion deletion, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(deletion.IsPrefix), deletion.IsPrefix);
        methodLog.LogParameter(nameof(deletion.UtcDueDate), deletion.UtcDueDate);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_object_key", deletion.ObjectKey, DbType.String);
        parameters.Add("p_is_prefix", deletion.IsPrefix, DbType.Boolean);
        parameters.Add("p_utc_due_date", deletion.UtcDueDate, DbType.DateTimeOffset);
        parameters.Add("p_created_by_id", deletion.CreatedById, DbType.Guid);
        parameters.Add("p_utc_created_date", deletion.UtcCreatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.StorageDeletions.Enqueue,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        StorageDeletion queuedDeletion = await connection.QuerySingleAsync<StorageDeletion>(command);

        methodLog.LogParameter(nameof(queuedDeletion.Id), queuedDeletion.Id);
        methodLog.LogSuccess();

        return queuedDeletion;
    }

    public async Task<IReadOnlyList<StorageDeletion>> GetDueAsync(DateTime utcNow, int limit, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(limit), limit);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_utc_now", utcNow, DbType.DateTimeOffset);
        parameters.Add("p_limit", limit, DbType.Int32);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.StorageDeletions.GetDue,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        IEnumerable<StorageDeletion> rows = await connection.QueryAsync<StorageDeletion>(command);
        List<StorageDeletion> deletions = rows.ToList();

        methodLog.LogCount(nameof(deletions), deletions);
        methodLog.LogSuccess();

        return deletions;
    }

    public async Task<int> DeleteAsync(StorageDeletion deletion, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(deletion.Id), deletion.Id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", deletion.Id, DbType.Guid);
        parameters.Add("p_utc_due_date", deletion.UtcDueDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.StorageDeletions.Delete,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        int deletedRows = await connection.ExecuteScalarAsync<int>(command);

        methodLog.LogParameter(nameof(deletedRows), deletedRows);
        methodLog.LogSuccess();

        return deletedRows;
    }

    public async Task<StorageDeletion?> RecordFailureAsync(StorageDeletion deletion, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(deletion.Id), deletion.Id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", deletion.Id, DbType.Guid);
        parameters.Add("p_updated_by_id", deletion.UpdatedById, DbType.Guid);
        parameters.Add("p_utc_updated_date", deletion.UtcUpdatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.StorageDeletions.RecordFailure,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        StorageDeletion? updatedDeletion = await connection.QuerySingleOrDefaultAsync<StorageDeletion>(command);

        bool isFound = updatedDeletion is not null;
        methodLog.LogParameter(nameof(isFound), isFound);
        methodLog.LogSuccess();

        return updatedDeletion;
    }
}
