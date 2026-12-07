using StikerinApi.Extensions;
using StikerinApi.Models.Constants;
using StikerinApi.Models.Exceptions;
using StikerinApi.Models.Responses;
using Microsoft.AspNetCore.Mvc;

namespace StikerinApi.Controllers;

/// <summary>
/// Base class for every controller. Each action wraps its body in try/catch and passes the
/// caught exception to HandleException, which converts it into an ApiResponse.
/// </summary>
[ApiController]
[Produces(ContentTypes.Json)]
public abstract class BaseController : ControllerBase
{
    private readonly ILogger _logger;

    protected BaseController(ILogger logger)
    {
        _logger = logger;
    }

    protected IActionResult OkResponse<T>(T data, string message)
    {
        ApiResponse<T> response = ApiResponse<T>.Ok(data, message);

        return StatusCode(StatusCodes.Status200OK, response);
    }

    protected IActionResult OkResponse(string message)
    {
        ApiResponse response = ApiResponse.Ok(message);

        return StatusCode(StatusCodes.Status200OK, response);
    }

    protected IActionResult CreatedResponse<T>(T data, string message)
    {
        ApiResponse<T> response = ApiResponse<T>.Ok(data, message);

        return StatusCode(StatusCodes.Status201Created, response);
    }

    protected IActionResult HandleException(Exception exception)
    {
        string traceId = HttpContext.GetTraceId();

        if (exception is AppException appException)
        {
            _logger.LogWarning("Application exception {ExceptionType}: {Message}", appException.GetType().Name, appException.Message);

            ApiResponse appErrorResponse = ApiResponse.Fail(appException.Message, appException.Errors, traceId);

            return StatusCode(appException.StatusCode, appErrorResponse);
        }

        bool isClientCancellation = exception is OperationCanceledException && HttpContext.RequestAborted.IsCancellationRequested;

        if (isClientCancellation)
        {
            return StatusCode(StatusCodes.Status499ClientClosedRequest);
        }

        _logger.LogError(exception, "Unhandled exception while processing {Method} {Path}", Request.Method, Request.Path);

        ApiResponse errorResponse = ApiResponse.Fail(ErrorMessages.Unexpected, new List<string>(), traceId);

        return StatusCode(StatusCodes.Status500InternalServerError, errorResponse);
    }
}
