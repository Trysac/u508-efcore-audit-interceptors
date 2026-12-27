namespace Trysac.EfcoreAuditInterceptors;

/// <summary>Options of <see cref="AuditInterceptor"/>.</summary>
public sealed class AuditOptions
{
    /// <summary>Gets a value indicating whether each save adds one <see cref="AuditEntry"/> per changed entity. Default false.</summary>
    public bool WriteChangeLog { get; init; }

    /// <summary>Gets the maximum number of characters of a string value kept in the change log. Default 4096.</summary>
    public int MaxValueLength { get; init; } = 4096;

    /// <summary>Gets the user stored when <see cref="ICurrentUser.UserName"/> is null or blank. Default "system".</summary>
    public string SystemUser { get; init; } = "system";
}
