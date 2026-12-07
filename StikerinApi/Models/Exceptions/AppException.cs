namespace StikerinApi.Models.Exceptions;

/// <summary>
/// Base class for every expected (business) exception. BaseController and the
/// ExceptionHandlingMiddleware translate these into an ApiResponse with the given status code.
/// </summary>
public abstract class AppException : Exception
{
    protected AppException(string message, int statusCode)
        : base(message)
    {
        StatusCode = statusCode;
        Errors = new List<string>();
    }

    protected AppException(string message, int statusCode, IEnumerable<string> errors)
        : base(message)
    {
        StatusCode = statusCode;
        Errors = errors.ToList();
    }

    public int StatusCode { get; }

    public IReadOnlyList<string> Errors { get; }
}
