using System.Diagnostics;

namespace StikerinApi.Extensions;

public static class HttpContextExtensions
{
    /// <summary>
    /// Returns the OpenTelemetry trace id when available so errors can be found in the tracing backend.
    /// Falls back to ASP.NET Core's TraceIdentifier.
    /// </summary>
    public static string GetTraceId(this HttpContext httpContext)
    {
        Activity? activity = Activity.Current;

        if (activity is not null)
        {
            return activity.TraceId.ToString();
        }

        return httpContext.TraceIdentifier;
    }
}
