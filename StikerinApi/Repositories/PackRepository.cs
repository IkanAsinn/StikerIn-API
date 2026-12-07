using System.Data;
using System.Text.Json;
using Dapper;
using StikerinApi.Extensions;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Logging;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Entities;
using Npgsql;

namespace StikerinApi.Repositories;

/// <summary>
/// Pack and sticker data access through Dapper and stored procedures only.
/// Business rules belong in PackService, never here.
/// </summary>
public class PackRepository : IPackRepository
{
    /// <summary>
    /// Stickers are sent to sp_stickers_replace_for_pack as one JSON array whose keys are the column names.
    /// </summary>
    private static readonly JsonSerializerOptions StickerJsonOptions = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<PackRepository> _logger;

    public PackRepository(NpgsqlDataSource dataSource, ILogger<PackRepository> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    public async Task<Pack?> GetByIdAsync(Guid id, Guid userId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(id), id);
        methodLog.LogParameter(nameof(userId), userId);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", id, DbType.Guid);
        parameters.Add("p_user_id", userId, DbType.Guid);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Packs.GetById,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        Pack? pack = await connection.QuerySingleOrDefaultAsync<Pack>(command);

        bool isFound = pack is not null;
        methodLog.LogParameter(nameof(isFound), isFound);
        methodLog.LogSuccess();

        return pack;
    }

    public async Task<(IReadOnlyList<Pack> Packs, IReadOnlyList<Sticker> Stickers)> GetChangesAsync(Guid userId, long? sinceChangeSeq, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(userId), userId);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_user_id", userId, DbType.Guid);
        parameters.Add("p_since_change_seq", sinceChangeSeq, DbType.Int64);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        // One snapshot for both reads, so packs and their stickers always belong together.
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        CommandDefinition packsCommand = new CommandDefinition(
            commandText: StoredProcedures.Packs.GetChanges,
            parameters: parameters,
            transaction: transaction,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        IEnumerable<Pack> packRows = await connection.QueryAsync<Pack>(packsCommand);
        List<Pack> packs = packRows.ToList();

        CommandDefinition stickersCommand = new CommandDefinition(
            commandText: StoredProcedures.Stickers.GetChanges,
            parameters: parameters,
            transaction: transaction,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        IEnumerable<Sticker> stickerRows = await connection.QueryAsync<Sticker>(stickersCommand);
        List<Sticker> stickers = stickerRows.ToList();

        await transaction.CommitAsync(cancellationToken);

        methodLog.LogCount(nameof(packs), packs);
        methodLog.LogCount(nameof(stickers), stickers);
        methodLog.LogSuccess();

        return (packs, stickers);
    }

    public async Task<IReadOnlyList<Sticker>> GetStickersByPackIdAsync(Guid packId, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(packId), packId);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_pack_id", packId, DbType.Guid);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Stickers.GetByPackId,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        IEnumerable<Sticker> rows = await connection.QueryAsync<Sticker>(command);
        List<Sticker> stickers = rows.ToList();

        methodLog.LogCount(nameof(stickers), stickers);
        methodLog.LogSuccess();

        return stickers;
    }

    public async Task<Pack?> CreateWithStickersAsync(Pack pack, IReadOnlyList<Sticker> stickers, IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(pack.Id), pack.Id);
        methodLog.LogCount(nameof(stickers), stickers);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", pack.Id, DbType.Guid);
        parameters.Add("p_user_id", pack.UserId, DbType.Guid);
        parameters.Add("p_name", pack.Name, DbType.String);
        parameters.Add("p_author", pack.Author, DbType.String);
        parameters.Add("p_is_animated", pack.IsAnimated, DbType.Boolean);
        parameters.Add("p_tray_file_id", pack.TrayFileId, DbType.Guid);
        parameters.Add("p_created_by_id", pack.CreatedById, DbType.Guid);
        parameters.Add("p_utc_created_date", pack.UtcCreatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);

        bool areFilesLocked = await TouchFilesAsync(connection, transaction, pack.UserId, fileIds, pack.CreatedById, pack.UtcCreatedDate, cancellationToken);

        if (!areFilesLocked)
        {
            await transaction.RollbackAsync(cancellationToken);

            methodLog.LogParameter(nameof(areFilesLocked), areFilesLocked);
            methodLog.LogSuccess();

            return null;
        }

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Packs.Create,
            parameters: parameters,
            transaction: transaction,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        Pack? createdPack = await connection.QuerySingleOrDefaultAsync<Pack>(command);

        if (createdPack is null)
        {
            await transaction.RollbackAsync(cancellationToken);

            bool isPackIdTaken = true;
            methodLog.LogParameter(nameof(isPackIdTaken), isPackIdTaken);
            methodLog.LogSuccess();

            return null;
        }

        bool areStickersSaved = await ReplaceStickersAsync(
            connection,
            transaction,
            pack.Id,
            stickers,
            pack.CreatedById,
            pack.UtcCreatedDate,
            cancellationToken);

        if (!areStickersSaved)
        {
            await transaction.RollbackAsync(cancellationToken);

            methodLog.LogParameter(nameof(areStickersSaved), areStickersSaved);
            methodLog.LogSuccess();

            return null;
        }

        await transaction.CommitAsync(cancellationToken);

        methodLog.LogSuccess();

        return createdPack;
    }

    public async Task<Pack?> UpdateWithStickersAsync(Pack pack, int baseVersion, IReadOnlyList<Sticker> stickers, IReadOnlyCollection<Guid> fileIds, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(pack.Id), pack.Id);
        methodLog.LogParameter(nameof(baseVersion), baseVersion);
        methodLog.LogCount(nameof(stickers), stickers);

        // Set by PackService before every update.
        Guid updatedById = pack.UpdatedById!.Value;
        DateTime utcUpdatedDate = pack.UtcUpdatedDate!.Value;

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", pack.Id, DbType.Guid);
        parameters.Add("p_user_id", pack.UserId, DbType.Guid);
        parameters.Add("p_version", baseVersion, DbType.Int32);
        parameters.Add("p_name", pack.Name, DbType.String);
        parameters.Add("p_author", pack.Author, DbType.String);
        parameters.Add("p_is_animated", pack.IsAnimated, DbType.Boolean);
        parameters.Add("p_tray_file_id", pack.TrayFileId, DbType.Guid);
        parameters.Add("p_updated_by_id", updatedById, DbType.Guid);
        parameters.Add("p_utc_updated_date", utcUpdatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken);

        bool areFilesLocked = await TouchFilesAsync(connection, transaction, pack.UserId, fileIds, updatedById, utcUpdatedDate, cancellationToken);

        if (!areFilesLocked)
        {
            await transaction.RollbackAsync(cancellationToken);

            methodLog.LogParameter(nameof(areFilesLocked), areFilesLocked);
            methodLog.LogSuccess();

            return null;
        }

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Packs.Update,
            parameters: parameters,
            transaction: transaction,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        Pack? updatedPack = await connection.QuerySingleOrDefaultAsync<Pack>(command);

        if (updatedPack is null)
        {
            await transaction.RollbackAsync(cancellationToken);

            bool isUpdated = false;
            methodLog.LogParameter(nameof(isUpdated), isUpdated);
            methodLog.LogSuccess();

            return null;
        }

        bool areStickersSaved = await ReplaceStickersAsync(
            connection,
            transaction,
            pack.Id,
            stickers,
            updatedById,
            utcUpdatedDate,
            cancellationToken);

        if (!areStickersSaved)
        {
            await transaction.RollbackAsync(cancellationToken);

            methodLog.LogParameter(nameof(areStickersSaved), areStickersSaved);
            methodLog.LogSuccess();

            return null;
        }

        await transaction.CommitAsync(cancellationToken);

        methodLog.LogParameter(nameof(updatedPack.Version), updatedPack.Version);
        methodLog.LogSuccess();

        return updatedPack;
    }

    public async Task<Pack?> SoftDeleteAsync(Pack pack, CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();
        methodLog.LogParameter(nameof(pack.Id), pack.Id);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_id", pack.Id, DbType.Guid);
        parameters.Add("p_user_id", pack.UserId, DbType.Guid);
        parameters.Add("p_updated_by_id", pack.UpdatedById, DbType.Guid);
        parameters.Add("p_utc_updated_date", pack.UtcUpdatedDate, DbType.DateTimeOffset);

        await using NpgsqlConnection connection = await _dataSource.OpenConnectionAsync(cancellationToken);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Packs.SoftDelete,
            parameters: parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        Pack? deletedPack = await connection.QuerySingleOrDefaultAsync<Pack>(command);

        bool isDeleted = deletedPack is not null;
        methodLog.LogParameter(nameof(isDeleted), isDeleted);
        methodLog.LogSuccess();

        return deletedPack;
    }

    /// <summary>
    /// Locks the files the pack points to and marks them as used now, so the cleanup job cannot delete them
    /// before the save commits. Returns false when one of them is not a confirmed file of the user any more.
    /// </summary>
    private static async Task<bool> TouchFilesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid userId,
        IReadOnlyCollection<Guid> fileIds,
        Guid actingUserId,
        DateTime utcActionDate,
        CancellationToken cancellationToken)
    {
        if (fileIds.Count == 0)
        {
            return true;
        }

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_user_id", userId, DbType.Guid);
        // DbType has no array types; Npgsql maps Guid[] given as DbType.Object to uuid[].
        parameters.Add("p_ids", fileIds.ToArray(), DbType.Object);
        parameters.Add("p_updated_by_id", actingUserId, DbType.Guid);
        parameters.Add("p_utc_updated_date", utcActionDate, DbType.DateTimeOffset);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Files.TouchConfirmed,
            parameters: parameters,
            transaction: transaction,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        int touchedFileCount = await connection.ExecuteScalarAsync<int>(command);

        return touchedFileCount == fileIds.Count;
    }

    /// <summary>
    /// Makes the pack's stickers exactly the given ones. New stickers get the acting user and date as their
    /// created_* values, changed ones as their updated_* values. Returns false when the pack does not end up
    /// with exactly these stickers, which happens when one of the ids already belongs to another pack.
    /// </summary>
    private static async Task<bool> ReplaceStickersAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid packId,
        IReadOnlyList<Sticker> stickers,
        Guid actingUserId,
        DateTime utcActionDate,
        CancellationToken cancellationToken)
    {
        string stickersJson = JsonSerializer.Serialize(stickers, StickerJsonOptions);

        DynamicParameters parameters = new DynamicParameters();
        parameters.Add("p_pack_id", packId, DbType.Guid);
        parameters.Add("p_stickers_json", stickersJson, DbType.String);
        parameters.Add("p_created_by_id", actingUserId, DbType.Guid);
        parameters.Add("p_utc_created_date", utcActionDate, DbType.DateTimeOffset);
        parameters.Add("p_updated_by_id", actingUserId, DbType.Guid);
        parameters.Add("p_utc_updated_date", utcActionDate, DbType.DateTimeOffset);

        CommandDefinition command = new CommandDefinition(
            commandText: StoredProcedures.Stickers.ReplaceForPack,
            parameters: parameters,
            transaction: transaction,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        int savedStickerCount = await connection.ExecuteScalarAsync<int>(command);

        return savedStickerCount == stickers.Count;
    }
}
