using System.Diagnostics;
using StikerinApi.Extensions;
using StikerinApi.Models.Constants;
using Microsoft.Extensions.Primitives;

namespace StikerinApi.Middlewares;

/// <summary>
/// Reads the X-Correlation-Id header (or falls back to the trace id), echoes it in the response,
/// tags the current trace with it and adds it to the logging scope.
/// </summary>
public class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        string correlationId = ResolveCorrelationId(context);

        context.Response.Headers[HttpHeaders.CorrelationId] = correlationId;

        Activity? activity = Activity.Current;

        if (activity is not null)
        {
            activity.SetTag(TelemetryConstants.CorrelationIdTag, correlationId);
        }

        Dictionary<string, object> logScope = new Dictionary<string, object>
        {
            [TelemetryConstants.CorrelationIdScopeKey] = correlationId
        };

        using (_logger.BeginScope(logScope))
        {
            await _next(context);
        }
    }

    private static string ResolveCorrelationId(HttpContext context)
    {
        bool hasHeader = context.Request.Headers.TryGetValue(HttpHeaders.CorrelationId, out StringValues headerValue);

        if (hasHeader && !StringValues.IsNullOrEmpty(headerValue))
        {
            return headerValue.ToString();
        }

        return context.GetTraceId();
    }
}
