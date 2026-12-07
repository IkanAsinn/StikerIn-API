namespace StikerinApi.Models.Constants;

/// <summary>
/// OpenAPI document and Swagger UI settings (Development only).
/// Their routes are written inline in Program.cs like every other route.
/// </summary>
public static class ApiDocumentation
{
    public const string DocumentName = "v1";
    public const string DocumentTitle = "StikerinApi";
    public const string SwaggerUiDocumentLabel = "StikerinApi v1";

    public const string BearerSchemeName = "Bearer";
    public const string BearerScheme = "bearer";
    public const string BearerFormat = "JWT";
    public const string BearerDescription = "Paste an access token issued by Authentik for the Stikerin provider.";
}
