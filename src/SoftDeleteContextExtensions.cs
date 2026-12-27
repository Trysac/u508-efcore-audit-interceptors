using Microsoft.EntityFrameworkCore;

namespace Trysac.EfcoreAuditInterceptors;

/// <summary>Context helpers for soft deleted entities.</summary>
public static class SoftDeleteContextExtensions
{
    /// <summary>
    /// Sets <see cref="ISoftDeletable.IsDeleted"/> to false and <see cref="ISoftDeletable.DeletedAt"/> to null;
    /// the change is written by the next save. A detached entity is attached first.
    /// </summary>
    /// <typeparam name="TEntity">The entity type.</typeparam>
    /// <param name="context">The context.</param>
    /// <param name="entity">The entity to restore, usually read with <c>IgnoreQueryFilters()</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> or <paramref name="entity"/> is null.</exception>
    public static void Restore<TEntity>(this DbContext context, TEntity entity)
        where TEntity : class, ISoftDeletable
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(entity);

        var entry = context.Entry(entity);
        if (entry.State is EntityState.Detached or EntityState.Deleted)
        {
            entry.State = EntityState.Unchanged;
        }

        var isDeleted = entry.Property(nameof(ISoftDeletable.IsDeleted));
        var deletedAt = entry.Property(nameof(ISoftDeletable.DeletedAt));
        isDeleted.CurrentValue = false;
        deletedAt.CurrentValue = null;
        if (entry.State != EntityState.Added)
        {
            isDeleted.IsModified = true;
            deletedAt.IsModified = true;
        }
    }
}
