using System.Diagnostics;
using StikerinApi.Models.Constants;

namespace StikerinApi.Logging;

/// <summary>
/// Standard lifecycle log for one method call. Create it with <c>_logger.BeginMethodLog()</c> in a
/// <c>using</c> declaration:
/// <list type="bullet">
///   <item>Creating it logs <c>&gt;&gt; ProductService.GetByIdAsync Start</c>.</item>
///   <item><see cref="LogParameter{TValue}"/> and <see cref="LogCount{TItem}"/> log safe inputs and sizes.</item>
///   <item><see cref="LogSuccess"/> marks the call as successful. Call it right before every successful return.</item>
///   <item>Disposing it logs <c>&gt;&gt; ProductService.GetByIdAsync Finish Success in 12.34 ms</c>.</item>
/// </list>
/// No try/catch is needed: if the scope is disposed without <see cref="LogSuccess"/> (an exception was thrown),
/// Finish reports <c>Error</c> as a warning. The exception itself, with its stack trace, is logged once by
/// <c>BaseController.HandleException</c> or <c>ExceptionHandlingMiddleware</c>, under the same trace id.
/// <para>
/// While the scope is alive, every log written in the call (nested repositories, Npgsql, nested services) carries
/// the <c>code.function.name</c> scope attribute, so one operation can be filtered in the OTLP backend.
/// </para>
/// <para>
/// Confidentiality: only scalar values can be logged (structs and length-limited strings), so whole payloads,
/// entities and lists cannot be dumped by accident. Never pass passwords, tokens, secrets, emails, phone
/// numbers, addresses or other personal data. Log ids, counts, flags and enum values instead.
/// </para>
/// </summary>
public sealed class MethodLogScope : IDisposable
{
    private readonly ILogger _logger;
    private readonly string _operation;
    private readonly long _startTimestamp;
    private readonly IDisposable? _loggerScope;
    private bool _isSuccessful;
    private bool _isDisposed;

    internal MethodLogScope(ILogger logger, string operation)
    {
        _logger = logger;
        _operation = operation;

        // A template scope (not a dictionary) so text sinks print the operation name instead of a type name.
        // The placeholder name is the scope attribute exported over OTLP (code.function.name).
        _loggerScope = logger.BeginScope("{" + TelemetryConstants.CodeFunctionScopeKey + "}", operation);
        _startTimestamp = Stopwatch.GetTimestamp();

        _logger.LogInformation(">> {Operation} Start", _operation);
    }

    /// <summary>
    /// Logs a non-confidential scalar input such as an id, a number, a date, a flag or an enum value.
    /// </summary>
    public void LogParameter<TValue>(string name, TValue value) where TValue : struct
    {
        _logger.LogInformation(">> {ParameterName}: {ParameterValue}", FormatName(name), value);
    }

    /// <summary>
    /// Logs a non-confidential string input such as a role name or a product name.
    /// Values longer than <see cref="LoggingLimits.MaxParameterValueLength"/> are truncated.
    /// </summary>
    public void LogParameter(string name, string? value)
    {
        _logger.LogInformation(">> {ParameterName}: {ParameterValue}", FormatName(name), Truncate(value));
    }

    /// <summary>
    /// Logs only the number of items in a collection, never its content.
    /// </summary>
    public void LogCount<TItem>(string name, IReadOnlyCollection<TItem> items)
    {
        _logger.LogInformation(">> {ParameterName} Count: {Count}", FormatName(name), items.Count);
    }

    /// <summary>
    /// Marks the call as successful. Call it right before every successful return.
    /// </summary>
    public void LogSuccess()
    {
        _isSuccessful = true;

        _logger.LogInformation(">> {Operation} Success", _operation);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;

        TimeSpan elapsed = Stopwatch.GetElapsedTime(_startTimestamp);
        double elapsedMilliseconds = Math.Round(elapsed.TotalMilliseconds, 2);

        // Without LogSuccess the method threw: report it as a warning. The exception is logged by the controller.
        LogLevel logLevel = _isSuccessful ? LogLevel.Information : LogLevel.Warning;
        string outcome = _isSuccessful ? "Success" : "Error";

        _logger.Log(logLevel, ">> {Operation} Finish {Outcome} in {ElapsedMilliseconds} ms", _operation, outcome, elapsedMilliseconds);

        _loggerScope?.Dispose();
    }

    private static string FormatName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return name;
        }

        string firstLetter = char.ToUpperInvariant(name[0]).ToString();

        return string.Concat(firstLetter, name.Substring(1));
    }

    private static string? Truncate(string? value)
    {
        if (value is null || value.Length <= LoggingLimits.MaxParameterValueLength)
        {
            return value;
        }

        string truncatedValue = value.Substring(0, LoggingLimits.MaxParameterValueLength);

        return string.Concat(truncatedValue, "...");
    }
}
