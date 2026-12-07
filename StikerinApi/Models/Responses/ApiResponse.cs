namespace StikerinApi.Models.Responses;

/// <summary>
/// Envelope returned by every endpoint when there is no data (errors, deletes).
/// </summary>
public class ApiResponse
{
    public bool Success { get; set; }

    public string Message { get; set; } = string.Empty;

    public IReadOnlyList<string> Errors { get; set; } = new List<string>();

    public string? TraceId { get; set; }

    public static ApiResponse Ok(string message)
    {
        return new ApiResponse
        {
            Success = true,
            Message = message
        };
    }

    public static ApiResponse Fail(string message, IReadOnlyList<string> errors, string? traceId)
    {
        return new ApiResponse
        {
            Success = false,
            Message = message,
            Errors = errors,
            TraceId = traceId
        };
    }
}

/// <summary>
/// Envelope returned by every endpoint that returns data.
/// </summary>
public class ApiResponse<T> : ApiResponse
{
    public T? Data { get; set; }

    public static ApiResponse<T> Ok(T data, string message)
    {
        return new ApiResponse<T>
        {
            Success = true,
            Message = message,
            Data = data
        };
    }
}
