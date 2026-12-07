namespace StikerinApi.Models.Constants;

/// <summary>
/// Allowed values of files.status.
/// </summary>
public static class FileStatuses
{
    /// <summary>An upload URL was handed out; the bytes have not been checked and do not count in the quota.</summary>
    public const string Pending = "pending";

    /// <summary>The object was found in the bucket with the declared size and is counted in the quota.</summary>
    public const string Confirmed = "confirmed";
}
