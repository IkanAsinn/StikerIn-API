using StikerinApi.Models.Constants;

namespace StikerinApi.Helpers;

/// <summary>
/// Rules per file kind, shared by the upload checks and the pack checks.
/// </summary>
public static class FileKindHelper
{
    /// <summary>
    /// The size limit of a kind, or null for an unknown kind.
    /// </summary>
    public static long? GetMaxBytes(string kind)
    {
        switch (kind)
        {
            case FileKinds.Source:
                return ValidationLimits.MaxSourceFileBytes;
            case FileKinds.Mask:
                return ValidationLimits.MaxMaskFileBytes;
            case FileKinds.LayerImage:
                return ValidationLimits.MaxLayerImageFileBytes;
            case FileKinds.Font:
                return ValidationLimits.MaxFontFileBytes;
            case FileKinds.Tray:
                return ValidationLimits.MaxTrayFileBytes;
            default:
                return null;
        }
    }
}
