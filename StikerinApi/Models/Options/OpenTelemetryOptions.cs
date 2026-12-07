using System.ComponentModel.DataAnnotations;

namespace StikerinApi.Models.Options;

/// <summary>
/// Bound from the "OpenTelemetry" section. Traces, metrics and logs are exported to this
/// OTLP endpoint over gRPC. The service.name resource attribute is the application name.
/// </summary>
public class OpenTelemetryOptions
{
    /// <summary>
    /// OTLP gRPC collector endpoint, e.g. http://localhost:4317.
    /// </summary>
    [Required]
    [Url]
    public string Endpoint { get; set; } = string.Empty;
}
