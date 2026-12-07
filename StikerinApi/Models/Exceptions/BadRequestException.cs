namespace StikerinApi.Models.Exceptions;

public class BadRequestException : AppException
{
    public BadRequestException(string message)
        : base(message, StatusCodes.Status400BadRequest)
    {
    }

    public BadRequestException(string message, IEnumerable<string> errors)
        : base(message, StatusCodes.Status400BadRequest, errors)
    {
    }
}
