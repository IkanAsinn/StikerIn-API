namespace StikerinApi.Interfaces.Services;

/// <summary>
/// Brings the database schema up to date from the embedded Data/Scripts files.
/// </summary>
public interface IDatabaseScriptService
{
    /// <summary>
    /// Runs every script not applied yet, in order. Returns how many ran.
    /// </summary>
    Task<int> ApplyPendingAsync(CancellationToken cancellationToken);
}
