namespace StikerinApi.Models.Constants;

/// <summary>
/// Regular expressions used by RegularExpression attributes on payloads.
/// </summary>
public static class ValidationPatterns
{
    /// <summary>SHA-256 as 64 hexadecimal characters, either case.</summary>
    public const string Sha256Hex = "^[0-9a-fA-F]{64}$";
}
