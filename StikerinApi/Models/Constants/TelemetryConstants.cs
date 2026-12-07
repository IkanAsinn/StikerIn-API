namespace StikerinApi.Models.Constants;

public static class TelemetryConstants
{
    public const string NpgsqlMeterName = "Npgsql";
    public const string CorrelationIdTag = "correlation.id";
    public const string CorrelationIdScopeKey = "CorrelationId";

    /// <summary>OpenTelemetry semantic convention attribute for the method being executed.</summary>
    public const string CodeFunctionScopeKey = "code.function.name";
}
