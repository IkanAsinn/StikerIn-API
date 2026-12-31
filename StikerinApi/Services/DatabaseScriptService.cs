using System.Reflection;
using StikerinApi.Extensions;
using StikerinApi.Interfaces.Repositories;
using StikerinApi.Interfaces.Services;
using StikerinApi.Logging;
using StikerinApi.Models.Constants;

namespace StikerinApi.Services;

/// <summary>
/// Applies the Data/Scripts files a database has not run yet, so a new script is deployed with the code that
/// needs it. The scripts are embedded in the assembly, run in name order, and each runs once. Called at
/// startup when Database:ApplyScriptsOnStartup is on; a failing script stops the start.
/// </summary>
public class DatabaseScriptService : IDatabaseScriptService
{
    private readonly IDatabaseScriptRepository _databaseScriptRepository;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DatabaseScriptService> _logger;

    public DatabaseScriptService(
        IDatabaseScriptRepository databaseScriptRepository,
        TimeProvider timeProvider,
        ILogger<DatabaseScriptService> logger)
    {
        _databaseScriptRepository = databaseScriptRepository;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> ApplyPendingAsync(CancellationToken cancellationToken)
    {
        using MethodLogScope methodLog = _logger.BeginMethodLog();

        IReadOnlySet<string> appliedScripts = await _databaseScriptRepository.AcquireAsync(cancellationToken);

        // Running old scripts over a database filled by hand would put old stored procedures back.
        if (appliedScripts.Count == 0 && await _databaseScriptRepository.HasTablesAsync(cancellationToken))
        {
            throw new InvalidOperationException(ErrorMessages.DatabaseScripts.NoRecords);
        }

        int appliedCount = 0;

        foreach (string scriptName in GetScriptNames())
        {
            if (appliedScripts.Contains(scriptName))
            {
                continue;
            }

            string sql = await ReadScriptAsync(scriptName, cancellationToken);

            await _databaseScriptRepository.ApplyAsync(
                Guid.CreateVersion7(),
                scriptName,
                sql,
                AuditConstants.SystemUserId,
                _timeProvider.GetUtcNow().UtcDateTime,
                cancellationToken);

            appliedCount++;
        }

        await _databaseScriptRepository.ReleaseAsync(cancellationToken);

        methodLog.LogParameter(nameof(appliedCount), appliedCount);
        methodLog.LogSuccess();

        return appliedCount;
    }

    /// <summary>
    /// The embedded script names. Their numeric prefix (001_, 002_, ...) is the order.
    /// </summary>
    private static List<string> GetScriptNames()
    {
        List<string> scriptNames = new List<string>();

        foreach (string resourceName in typeof(DatabaseScriptService).Assembly.GetManifestResourceNames())
        {
            if (resourceName.StartsWith(DatabaseScriptConstants.ResourcePrefix, StringComparison.Ordinal))
            {
                scriptNames.Add(resourceName.Substring(DatabaseScriptConstants.ResourcePrefix.Length));
            }
        }

        scriptNames.Sort(StringComparer.Ordinal);

        return scriptNames;
    }

    private static async Task<string> ReadScriptAsync(string scriptName, CancellationToken cancellationToken)
    {
        Assembly assembly = typeof(DatabaseScriptService).Assembly;
        string resourceName = DatabaseScriptConstants.ResourcePrefix + scriptName;

        await using Stream stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(string.Format(ErrorMessages.DatabaseScripts.Missing, resourceName));
        using StreamReader reader = new StreamReader(stream);

        return await reader.ReadToEndAsync(cancellationToken);
    }
}
