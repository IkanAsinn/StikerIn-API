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
/// User data access through Dapper and stored procedures only.
/// Business rules belong in UserService, never here.
/// </summary>
public class UserRepository : IUserRepository
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<UserRepository> _logger;

    public UserRepository(NpgsqlDataSource dataSource, ILogger<UserRepository> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    public async Task<User?> GetBySubjectAsync(string subject, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_subject", subject, DbType.String);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Users.GetBySubject,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        User? user = await connection.QuerySingleOrDefaultAsync<User>(command);

        bool isFound = user is not null;
        methodLog.LogParameter(nameof(isFound), isFound);
        methodLog.LogSuccess();

        return user;
    }

    public async Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", id, DbType.Guid);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Users.GetById,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        User? user = await connection.QuerySingleOrDefaultAsync<User>(command);

        bool isFound = user is not null;
        methodLog.LogParameter(nameof(isFound), isFound);
        methodLog.LogSuccess();

        return user;
    }

    public async Task<int> DeleteAsync(Guid id, IReadOnlyList<string> objectKeyPrefixes, DateTime utcDueDate, DateTime utcNow, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);
        methodLog.LogCount(nameof(objectKeyPrefixes), objectKeyPrefixes);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", id, DbType.Guid);
        // DbType has no array types; Npgsql maps string[] given as DbType.Object to text[].
        parameters.Add("p_object_key_prefixes", objectKeyPrefixes.ToArray(), DbType.Object);
        parameters.Add("p_utc_due_date", utcDueDate, DbType.DateTimeOffset);
        // The user deletes their own account, so they are the creator of the queued deletes.
        parameters.Add("p_created_by_id", id, DbType.Guid);
        parameters.Add("p_utc_created_date", utcNow, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Users.Delete,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        int deletedRows = await connection.ExecuteScalarAsync<int>(command);

        methodLog.LogParameter(nameof(deletedRows), deletedRows);
        methodLog.LogSuccess();

        return deletedRows;
    }

    public async Task<User> CreateIfMissingAsync(User user, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(user.Id), user.Id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", user.Id, DbType.Guid);
        parameters.Add("p_subject", user.Subject, DbType.String);
        parameters.Add("p_quota_bytes", user.QuotaBytes, DbType.Int64);
        parameters.Add("p_created_by_id", user.CreatedById, DbType.Guid);
        parameters.Add("p_utc_created_date", user.UtcCreatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Users.CreateIfMissing,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        User storedUser = await connection.QuerySingleAsync<User>(command);

        bool isCreated = storedUser.Id == user.Id;
        methodLog.LogParameter(nameof(isCreated), isCreated);
        methodLog.LogSuccess();

        return storedUser;
    }
}
