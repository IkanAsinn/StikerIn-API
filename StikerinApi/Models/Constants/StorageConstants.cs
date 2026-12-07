namespace StikerinApi.Models.Constants;

public static class StorageConstants
{
    /// <summary>
    /// Object key in the bucket: {0} = user id, {1} = file id. No file names, so nothing personal ends up in keys.
    /// </summary>
    public const string ObjectKeyFormat = "u/{0}/{1}";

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
