using StikerinApi.Extensions;
using StikerinApi.Helpers;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Exceptions;
using StikerinApi.Models.Responses;

namespace StikerinApi.Middlewares;

/// <summary>
/// Safety net for exceptions thrown outside controller actions (other middlewares, filters, model binding).
/// Exceptions inside controller actions are handled by BaseController.HandleException.
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted)
            {
                throw;
            }

            await WriteErrorResponseAsync(context, exception);
        }
    }

    private async Task WriteErrorResponseAsync(HttpContext context, Exception exception)
    {
        string traceId = context.GetTraceId();

        if (exception is AppException appException)
        {
            _logger.LogWarning("Application exception {ExceptionType}: {Message}", appException.GetType().Name, appException.Message);

            ApiResponse appErrorResponse = ApiResponse.Fail(appException.Message, appException.Errors, traceId);
            await HttpResponseHelper.WriteApiResponseAsync(context.Response, appException.StatusCode, appErrorResponse);

            return;
        }

        _logger.LogError(exception, "Unhandled exception while processing {Method} {Path}", context.Request.Method, context.Request.Path);

        ApiResponse errorResponse = ApiResponse.Fail(ErrorMessages.Unexpected, new List<string>(), traceId);
        await HttpResponseHelper.WriteApiResponseAsync(context.Response, StatusCodes.Status500InternalServerError, errorResponse);
    }
}
