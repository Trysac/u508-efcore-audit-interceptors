namespace Trysac.EfcoreAuditInterceptors;

/// <summary>The values stored in <see cref="AuditEntry.Action"/>.</summary>
public static class AuditActions
{
    /// <summary>An entity was inserted.</summary>
    public const string Insert = "Insert";

    /// <summary>An entity was updated.</summary>
    public const string Update = "Update";

    /// <summary>An entity was deleted, softly or hard.</summary>
    public const string Delete = "Delete";

    /// <summary>A soft deleted entity was restored.</summary>
    public const string Restore = "Restore";
}
