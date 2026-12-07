namespace StikerinApi.Models.Entities;

/// <summary>
/// Maps to the public.files table: metadata of an object in the SeaweedFS bucket.
/// Named StoredFile so it does not clash with System.IO.File.
/// </summary>
public class StoredFile : AuditableEntity
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    /// <summary>
    /// One of FileKinds.
    /// </summary>
    public string Kind { get; set; } = string.Empty;

    public string ObjectKey { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    /// <summary>
    /// Lowercase hex. Declared by the phone and used to skip uploading the same bytes twice.
    /// </summary>
    public string Sha256 { get; set; } = string.Empty;

    /// <summary>
    /// One of FileStatuses.
    /// </summary>
    public string Status { get; set; } = string.Empty;
}
