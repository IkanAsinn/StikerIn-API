namespace StikerinApi.Interfaces.Repositories;

/// <summary>
/// Runs the Data/Scripts files and records which ones ran.
/// </summary>
public interface IDatabaseScriptRepository
{
    /// <summary>
    /// Takes the runner's lock, creates the tracking table if needed and returns the names of the scripts
    /// already applied. Call <see cref="ReleaseAsync"/> when done.
    /// </summary>
    Task<IReadOnlySet<string>> AcquireAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Whether the database already has the application's tables, recorded or not.
    /// </summary>
    Task<bool> HasTablesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Runs one script and records it in one transaction, so a failing script leaves nothing behind.
    /// </summary>
    Task ApplyAsync(Guid id, string scriptName, string sql, Guid createdById, DateTime utcCreatedDate, CancellationToken cancellationToken);

    Task ReleaseAsync(CancellationToken cancellationToken);
}
