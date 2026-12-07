namespace StikerinApi.Models.Entities;

/// <summary>
/// Audit fields that every entity must have. Dapper entities inherit this class;
/// Identity entities (which must inherit Identity base classes) declare the same four properties.
/// Columns: created_by_id, utc_created_date, updated_by_id, utc_updated_date.
/// </summary>
public abstract class AuditableEntity
{
    /// <summary>
    /// Id of the user who created the row (AuditConstants.SystemUserId for system/seed operations).
    /// </summary>
    public Guid CreatedById { get; set; }

    public DateTime UtcCreatedDate { get; set; }

    /// <summary>
    /// Id of the user who last updated the row. Null until the first update.
    /// </summary>
    public Guid? UpdatedById { get; set; }

    public DateTime? UtcUpdatedDate { get; set; }
}
