namespace Trysac.EfcoreAuditInterceptors;

/// <summary>Marks an entity that is soft deleted by <see cref="SoftDeleteInterceptor"/> instead of removed.</summary>
public interface ISoftDeletable
{
    /// <summary>Gets or sets a value indicating whether the entity is deleted.</summary>
    bool IsDeleted { get; set; }

    /// <summary>Gets or sets the instant of the soft delete, or <see langword="null"/> when not deleted.</summary>
    DateTimeOffset? DeletedAt { get; set; }
}
