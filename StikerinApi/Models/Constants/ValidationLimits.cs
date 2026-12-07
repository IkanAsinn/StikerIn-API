namespace StikerinApi.Models.Constants;

/// <summary>
/// Limits used by DataAnnotation attributes on payloads.
/// RangeAttribute with typeof(decimal) requires string bounds.
/// </summary>
public static class ValidationLimits
{
    public const string MinimumPrice = "0.01";
    public const string MaximumPrice = "999999999";

    public const int EmailMaxLength = 256;
    public const int PersonNameMaxLength = 100;
    public const int ProductNameMinLength = 2;
    public const int ProductNameMaxLength = 200;
    public const int ProductDescriptionMaxLength = 1000;
}
