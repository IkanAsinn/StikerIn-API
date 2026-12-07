namespace StikerinApi.Models.Exceptions;

/// <summary>
/// The user's backup storage quota does not have room for the file.
/// </summary>
public class QuotaExceededException : AppException
{
    public QuotaExceededException(string message)
        : base(message, StatusCodes.Status413PayloadTooLarge)
    {
    }
}
