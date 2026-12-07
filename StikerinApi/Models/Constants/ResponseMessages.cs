namespace StikerinApi.Models.Constants;

/// <summary>
/// Messages returned to clients in ApiResponse.Message.
/// </summary>
public static class ResponseMessages
{
    public static class Users
    {
        public const string CurrentUserRetrieved = "Current user retrieved successfully.";
        public const string CurrentUserDeleted = "Account and all backed up data deleted successfully.";
    }

    public static class Files
    {
        public const string UploadCreated = "Upload URL created successfully.";
        public const string AlreadyUploaded = "File is already uploaded.";
        public const string Confirmed = "File confirmed successfully.";
        public const string DownloadCreated = "Download URL created successfully.";
    }

    public static class Packs
    {
        public const string ChangesRetrieved = "Pack changes retrieved successfully.";
        public const string RetrievedOne = "Pack retrieved successfully.";
        public const string Created = "Pack created successfully.";
        public const string Updated = "Pack updated successfully.";
        public const string Deleted = "Pack deleted successfully.";
    }
}
