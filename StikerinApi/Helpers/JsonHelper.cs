using System.Text.Json;

namespace StikerinApi.Helpers;

/// <summary>
/// Serializes objects with the same conventions as the MVC JSON output (camelCase).
/// Use it wherever a response is written manually (e.g. middlewares).
/// </summary>
public static class JsonHelper
{
    private static readonly JsonSerializerOptions DefaultOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

    public static string Serialize<T>(T value)
    {
        return JsonSerializer.Serialize(value, DefaultOptions);
    }

    /// <summary>
    /// Turns a stored JSON document (a jsonb column read as text) back into a JsonElement,
    /// so it is written to the response as JSON rather than as a string.
    /// </summary>
    public static JsonElement ParseElement(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);

        return document.RootElement.Clone();
    }
}
