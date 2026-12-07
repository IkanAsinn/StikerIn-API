using StikerinApi.Models.Constants;
using StikerinApi.Models.Responses;

namespace StikerinApi.Helpers;

/// <summary>
/// Writes an ApiResponse directly to the HTTP response. Used outside of controllers
/// (middlewares, authentication events) so every response keeps the same envelope.
/// </summary>
public static class HttpResponseHelper
{
    public static async Task WriteApiResponseAsync(HttpResponse response, int statusCode, ApiResponse body)
    {
        response.StatusCode = statusCode;
        response.ContentType = ContentTypes.Json;

        string json = JsonHelper.Serialize(body);

        await response.WriteAsync(json);
    }
}
