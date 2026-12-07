namespace StikerinApi.Models.Constants;

/// <summary>
/// Limits applied by MethodLogScope so a single log line can never carry a large blob.
/// </summary>
public static class LoggingLimits
{
    public const int MaxParameterValueLength = 100;
}
