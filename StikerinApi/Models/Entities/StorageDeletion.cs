namespace StikerinApi.Models.Entities;

/// <summary>
/// Maps to the public.storage_deletions table: an object (or every object under a prefix) that must be
/// deleted from the bucket. The row stays until the delete succeeds, so a failed delete is retried.
/// </summary>
public class StorageDeletion : AuditableEntity
{
    public Guid Id { get; set; }

    /// <summary>
    /// A full object key, or a key prefix when IsPrefix is true.
    /// </summary>
    public string ObjectKey { get; set; } = string.Empty;

    public bool IsPrefix { get; set; }

    /// <summary>
    /// Not deleted before this time, e.g. until every upload URL for the key has expired.
    /// </summary>
    public DateTime UtcDueDate { get; set; }

    public int AttemptCount { get; set; }
}
