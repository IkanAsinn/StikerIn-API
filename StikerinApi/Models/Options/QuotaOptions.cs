using System.ComponentModel.DataAnnotations;

namespace StikerinApi.Models.Options;

/// <summary>
/// Bound from the "Quota" section. Inject as IOptions&lt;QuotaOptions&gt;.
/// </summary>
public class QuotaOptions
{
    /// <summary>
    /// Backup storage given to a new user. Default: 200 MB.
    /// </summary>
    [Range(0, long.MaxValue)]
    public long DefaultQuotaBytes { get; set; } = 209715200;
}
