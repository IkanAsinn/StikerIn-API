using System.Data;
using Dapper;
using StikerinApi.Extensions;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Logging;
using StikerinApi.Models.Constants;
using Npgsql;

namespace StikerinApi.Repositories;

/// <summary>
/// Runs the embedded Data/Scripts files. The one repository that uses plain SQL: the scripts are the schema,
/// and on a new database no stored procedure exists yet. Holds one connection, and with it the advisory
/// lock, from Acquire to Release. Used once, at startup.
/// </summary>
public sealed class DatabaseScriptRepository : IDatabaseScriptRepository, IAsyncDisposable
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<DatabaseScriptRepository> _logger;
    private NpgsqlConnection? _connection;

    public DatabaseScriptRepository(NpgsqlDataSource dataSource, ILogger<DatabaseScriptRepository> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    public async Task<IReadOnlySet<string>> AcquireAsync(CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        _connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_key", DatabaseScriptConstants.AdvisoryLockKey, DbType.Int64);

        await _connection.ExecuteAsync(new CommandDefinition(
            DatabaseScriptConstants.Lock,
            parameters,
            cancellationToken: cancellationToken));

        await _connection.ExecuteAsync(new CommandDefinition(
            DatabaseScriptConstants.CreateTrackingTable,
            cancellationToken: cancellationToken));

        IEnumerable<string> names = await _connection.QueryAsync<string>(new CommandDefinition(
            DatabaseScriptConstants.GetAppliedNames,
            cancellationToken: cancellationToken));

        HashSet<string> appliedScripts = new HashSet<string>(names, StringComparer.Ordinal);

        methodLog.LogCount(nameof(appliedScripts), appliedScripts);
        methodLog.LogSuccess();

        return appliedScripts;
    }

    public async Task<bool> HasTablesAsync(CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        bool hasTables = await GetConnection().ExecuteScalarAsync<bool>(new CommandDefinition(
            DatabaseScriptConstants.HasTables,
            cancellationToken: cancellationToken));

        methodLog.LogParameter(nameof(hasTables), hasTables);
        methodLog.LogSuccess();

        return hasTables;
    }

    public async Task ApplyAsync(Guid id, string scriptName, string sql, Guid createdById, DateTime utcCreatedDate, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(scriptName), scriptName);

        NpgsqlConnection connection = GetConnection();
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteAsync(new CommandDefinition(
            sql,
            transaction: transaction,
            cancellationToken: cancellationToken));

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", id, DbType.Guid);
        parameters.Add("p_script_name", scriptName, DbType.String);
        parameters.Add("p_created_by_id", createdById, DbType.Guid);
        parameters.Add("p_utc_created_date", utcCreatedDate, DbType.DateTimeOffset);

        await connection.ExecuteAsync(new CommandDefinition(
            DatabaseScriptConstants.RecordApplied,
            parameters,
            transaction,
            cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);

        methodLog.LogSuccess();
    }

    public async Task ReleaseAsync(CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_key", DatabaseScriptConstants.AdvisoryLockKey, DbType.Int64);

        await GetConnection().ExecuteAsync(new CommandDefinition(
            DatabaseScriptConstants.Unlock,
            parameters,
            cancellationToken: cancellationToken));

        await DisposeAsync();

        methodLog.LogSuccess();
    }

    /// <summary>
    /// Closing the connection also releases the lock, if a script failed and Release was never reached.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    private NpgsqlConnection GetConnection()
    {
        if (_connection is null)
        {
            throw new InvalidOperationException(ErrorMessages.DatabaseScripts.NotAcquired);
        }

        return _connection;
    }
}
