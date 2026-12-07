namespace StikerinApi.Models.Constants;

public static class StorageConstants
{
    /// <summary>
    /// Key a phone uploads a file to: {0} = user id, {1} = file id. Upload URLs are only ever signed for
    /// these keys. No file names, so nothing personal ends up in keys.
    /// </summary>
    public const string UploadObjectKeyFormat = "uploads/{0}/{1}";

    /// <summary>
    /// Key of a confirmed file, copied from its upload key on confirm: {0} = user id, {1} = file id,
    /// {2} = a new UUIDv7 per confirm. No upload URL is ever signed for it, so its bytes never change.
    /// </summary>
    public const string ConfirmedObjectKeyFormat = "u/{0}/{1}/{2}";

    /// <summary>
    /// Prefix of every upload key of one user: {0} = user id.
    /// </summary>
    public const string UserUploadKeyPrefixFormat = "uploads/{0}/";

    /// <summary>
    /// Prefix of every object of one user: {0} = user id.
    /// </summary>
    public const string UserObjectKeyPrefixFormat = "u/{0}/";

    /// <summary>
    /// DI key of the S3 client that talks to SeaweedFS over the internal network (HEAD, DELETE).
    /// </summary>
    public const string InternalClientKey = "storage-internal";

    /// <summary>
    /// DI key of the S3 client used only to sign URLs for phones, with the public endpoint as host.
    /// </summary>
    public const string PublicClientKey = "storage-public";
}
