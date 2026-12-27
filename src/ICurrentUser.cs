namespace Trysac.EfcoreAuditInterceptors;

/// <summary>Provides the user on whose behalf a save is made.</summary>
public interface ICurrentUser
{
    /// <summary>Gets the name or identifier of the current user, or <see langword="null"/> when there is none.</summary>
    string? UserName { get; }
}
