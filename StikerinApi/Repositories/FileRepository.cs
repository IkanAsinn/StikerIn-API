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
/// File metadata and quota accounting through Dapper and stored procedures only.
/// Business rules belong in FileService, never here.
/// </summary>
public class FileRepository : IFileRepository
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<FileRepository> _logger;

    public FileRepository(NpgsqlDataSource dataSource, ILogger<FileRepository> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    public async Task<StoredFile?> GetByIdAsync(Guid id, Guid userId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);
        methodLog.LogParameter(nameof(userId), userId);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", id, DbType.Guid);
        parameters.Add("p_user_id", userId, DbType.Guid);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Files.GetById,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        StoredFile? file = await connection.QuerySingleOrDefaultAsync<StoredFile>(command);

        bool isFound = file is not null;
        methodLog.LogParameter(nameof(isFound), isFound);
        methodLog.LogSuccess();

        return file;
    }

    public async Task<StoredFile?> GetBySha256Async(Guid userId, string sha256, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(userId), userId);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_user_id", userId, DbType.Guid);
        parameters.Add("p_sha256", sha256, DbType.String);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Files.GetBySha256,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        StoredFile? file = await connection.QuerySingleOrDefaultAsync<StoredFile>(command);

        bool isFound = file is not null;
        methodLog.LogParameter(nameof(isFound), isFound);
        methodLog.LogSuccess();

        return file;
    }

    public async Task<StoredFile> CreateIfMissingAsync(StoredFile file, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(file.Id), file.Id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", file.Id, DbType.Guid);
        parameters.Add("p_user_id", file.UserId, DbType.Guid);
        parameters.Add("p_kind", file.Kind, DbType.String);
        parameters.Add("p_object_key", file.ObjectKey, DbType.String);
        parameters.Add("p_size_bytes", file.SizeBytes, DbType.Int64);
        parameters.Add("p_sha256", file.Sha256, DbType.String);
        parameters.Add("p_status", file.Status, DbType.String);
        parameters.Add("p_created_by_id", file.CreatedById, DbType.Guid);
        parameters.Add("p_utc_created_date", file.UtcCreatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Files.CreateIfMissing,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        StoredFile storedFile = await connection.QuerySingleAsync<StoredFile>(command);

        bool isCreated = storedFile.Id == file.Id;
        methodLog.LogParameter(nameof(isCreated), isCreated);
        methodLog.LogSuccess();

        return storedFile;
    }

    public async Task<StoredFile?> UpdatePendingAsync(StoredFile file, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(file.Id), file.Id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", file.Id, DbType.Guid);
        parameters.Add("p_user_id", file.UserId, DbType.Guid);
        parameters.Add("p_kind", file.Kind, DbType.String);
        parameters.Add("p_size_bytes", file.SizeBytes, DbType.Int64);
        parameters.Add("p_updated_by_id", file.UpdatedById, DbType.Guid);
        parameters.Add("p_utc_updated_date", file.UtcUpdatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Files.UpdatePending,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        StoredFile? updatedFile = await connection.QuerySingleOrDefaultAsync<StoredFile>(command);

        bool isUpdated = updatedFile is not null;
        methodLog.LogParameter(nameof(isUpdated), isUpdated);
        methodLog.LogSuccess();

        return updatedFile;
    }

    public async Task<StoredFile?> ConfirmAndAddUsedBytesAsync(StoredFile file, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(file.Id), file.Id);
        methodLog.LogParameter(nameof(file.SizeBytes), file.SizeBytes);

        DynamicParameters statusParameters = new DynamicParameters();
        statusParameters.Add("p_id", file.Id, DbType.Guid);
        statusParameters.Add("p_user_id", file.UserId, DbType.Guid);
        statusParameters.Add("p_size_bytes", file.SizeBytes, DbType.Int64);
        statusParameters.Add("p_object_key", file.ObjectKey, DbType.String);
        statusParameters.Add("p_updated_by_id", file.UpdatedById, DbType.Guid);
        statusParameters.Add("p_utc_updated_date", file.UtcUpdatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);

        CommandDefinition statusCommand = new CommandDefinition(
            commandText: StoredProcedures.Files.Confirm,
            parameters: statusParameters,
            transaction: transaction,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        StoredFile? updatedFile = await connection.QuerySingleOrDefaultAsync<StoredFile>(statusCommand);

        if (updatedFile is null)
        {
            await transaction.RollbackAsync(cancellationToken);

            bool isConfirmed = false;
            methodLog.LogParameter(nameof(isConfirmed), isConfirmed);
            methodLog.LogSuccess();

            return null;
        }

        DynamicParameters quotaParameters = new DynamicParameters();
        quotaParameters.Add("p_id", updatedFile.UserId, DbType.Guid);
        quotaParameters.Add("p_used_bytes", updatedFile.SizeBytes, DbType.Int64);
        quotaParameters.Add("p_updated_by_id", file.UpdatedById, DbType.Guid);
        quotaParameters.Add("p_utc_updated_date", file.UtcUpdatedDate, DbType.DateTimeOffset);

        CommandDefinition quotaCommand = new CommandDefinition(
            commandText: StoredProcedures.Users.AddUsedBytes,
            parameters: quotaParameters,
            transaction: transaction,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        User? chargedUser = await connection.QuerySingleOrDefaultAsync<User>(quotaCommand);

        if (chargedUser is null)
        {
            await transaction.RollbackAsync(cancellationToken);

            bool hasQuotaRoom = false;
            methodLog.LogParameter(nameof(hasQuotaRoom), hasQuotaRoom);
            methodLog.LogSuccess();

            return null;
        }

        await transaction.CommitAsync(cancellationToken);

        methodLog.LogSuccess();

        return updatedFile;
    }

    public async Task<StoredFile?> TouchAsync(StoredFile file, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(file.Id), file.Id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", file.Id, DbType.Guid);
        parameters.Add("p_user_id", file.UserId, DbType.Guid);
        parameters.Add("p_updated_by_id", file.UpdatedById, DbType.Guid);
        parameters.Add("p_utc_updated_date", file.UtcUpdatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Files.Touch,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        StoredFile? touchedFile = await connection.QuerySingleOrDefaultAsync<StoredFile>(command);

        bool isFound = touchedFile is not null;
        methodLog.LogParameter(nameof(isFound), isFound);
        methodLog.LogSuccess();

        return touchedFile;
    }

    public async Task<IReadOnlyList<StoredFile>> GetCleanupCandidatesAsync(DateTime utcPendingBefore, DateTime utcUnreferencedBefore, int limit, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(utcPendingBefore), utcPendingBefore);
        methodLog.LogParameter(nameof(utcUnreferencedBefore), utcUnreferencedBefore);
        methodLog.LogParameter(nameof(limit), limit);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_utc_pending_before", utcPendingBefore, DbType.DateTimeOffset);
        parameters.Add("p_utc_unreferenced_before", utcUnreferencedBefore, DbType.DateTimeOffset);
        parameters.Add("p_limit", limit, DbType.Int32);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Files.GetCleanupCandidates,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        IEnumerable<StoredFile> rows = await connection.QueryAsync<StoredFile>(command);
        List<StoredFile> candidates = rows.ToList();

        methodLog.LogCount(nameof(candidates), candidates);
        methodLog.LogSuccess();

        return candidates;
    }

    public async Task<StoredFile?> DeleteUnusedAsync(StoredFile file, DateTime utcPendingBefore, DateTime utcUnreferencedBefore, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(file.Id), file.Id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", file.Id, DbType.Guid);
        parameters.Add("p_user_id", file.UserId, DbType.Guid);
        parameters.Add("p_utc_pending_before", utcPendingBefore, DbType.DateTimeOffset);
        parameters.Add("p_utc_unreferenced_before", utcUnreferencedBefore, DbType.DateTimeOffset);
        parameters.Add("p_updated_by_id", file.UpdatedById, DbType.Guid);
        parameters.Add("p_utc_updated_date", file.UtcUpdatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Files.DeleteUnused,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        StoredFile? deletedFile = await connection.QuerySingleOrDefaultAsync<StoredFile>(command);

        bool isDeleted = deletedFile is not null;
        methodLog.LogParameter(nameof(isDeleted), isDeleted);
        methodLog.LogSuccess();

        return deletedFile;
    }

    public async Task<IReadOnlyList<StoredFile>> GetConfirmedByIdsAsync(Guid userId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(userId), userId);
        methodLog.LogCount(nameof(ids), ids);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_user_id", userId, DbType.Guid);
        // DbType has no array types; Npgsql maps Guid[] given as DbType.Object to uuid[].
        parameters.Add("p_ids", ids.ToArray(), DbType.Object);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Files.GetConfirmedByIds,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        IEnumerable<StoredFile> rows = await connection.QueryAsync<StoredFile>(command);
        List<StoredFile> files = rows.ToList();

        methodLog.LogCount(nameof(files), files);
        methodLog.LogSuccess();

        return files;
    }

    public async Task<long> GetReservedBytesAsync(Guid userId, DateTime utcSince, string excludedSha256, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(userId), userId);
        methodLog.LogParameter(nameof(utcSince), utcSince);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_user_id", userId, DbType.Guid);
        parameters.Add("p_utc_since", utcSince, DbType.DateTimeOffset);
        parameters.Add("p_exclude_sha256", excludedSha256, DbType.String);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Files.GetReservedBytes,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        long reservedBytes = await connection.ExecuteScalarAsync<long>(command);

        methodLog.LogParameter(nameof(reservedBytes), reservedBytes);
        methodLog.LogSuccess();

        return reservedBytes;
    }
}
