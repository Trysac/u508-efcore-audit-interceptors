namespace Trysac.EfcoreAuditInterceptors;

/// <summary>Marks an entity whose creation and last update are stamped by <see cref="AuditInterceptor"/>.</summary>
public interface IAuditable
{
    /// <summary>Gets or sets the instant the entity was inserted.</summary>
    DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets the user that inserted the entity.</summary>
    string CreatedBy { get; set; }

    /// <summary>Gets or sets the instant of the last update, or <see langword="null"/> when never updated.</summary>
    DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>Gets or sets the user of the last update, or <see langword="null"/> when never updated.</summary>
    string? UpdatedBy { get; set; }
}
