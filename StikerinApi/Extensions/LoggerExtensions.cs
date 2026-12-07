using System.Runtime.CompilerServices;
using StikerinApi.Logging;

namespace StikerinApi.Extensions;

public static class LoggerExtensions
{
    /// <summary>
    /// Starts the standard method log. The operation name is built from the logger category and the
    /// calling method, e.g. <c>ProductService.GetByIdAsync</c>, so nothing has to be typed by hand.
    /// <code>
    /// using MethodLogScope methodLog = _logger.BeginMethodLog();
    /// methodLog.LogParameter(nameof(id), id);
    ///
    /// ...
    ///
    /// methodLog.LogSuccess();
    /// return response;
    /// </code>
    /// No try/catch: if the method throws, Finish reports Error and the controller logs the exception.
    /// </summary>
    public static MethodLogScope BeginMethodLog<TCategory>(
        this ILogger<TCategory> logger,
        [CallerMemberName] string? methodName = null)
    {
        string operation = string.Concat(typeof(TCategory).Name, ".", methodName);

        return new MethodLogScope(logger, operation);
    }
}
