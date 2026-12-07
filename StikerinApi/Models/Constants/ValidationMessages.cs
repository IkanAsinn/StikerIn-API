namespace StikerinApi.Models.Constants;

/// <summary>
/// DataAnnotation error messages. {0} is the property name, {1} and {2} are the attribute arguments.
/// </summary>
public static class ValidationMessages
{
    public const string Required = "{0} is required.";
    public const string InvalidEmail = "{0} must be a valid email address.";
    public const string MaxLength = "{0} must not exceed {1} characters.";
    public const string LengthRange = "{0} must be between {2} and {1} characters.";
    public const string Range = "{0} must be between {1} and {2}.";
}
