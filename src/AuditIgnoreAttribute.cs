namespace Trysac.EfcoreAuditInterceptors;

/// <summary>Excludes a property from <see cref="AuditEntry.Changes"/>, for example a password hash.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
public sealed class AuditIgnoreAttribute : Attribute
{
}
