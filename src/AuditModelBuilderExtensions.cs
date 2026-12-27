using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace Trysac.EfcoreAuditInterceptors;

/// <summary>Model configuration helpers of this library.</summary>
public static class AuditModelBuilderExtensions
{
    /// <summary>
    /// Adds the named query filter <c>soft-delete</c> to every root entity type that implements
    /// <see cref="ISoftDeletable"/>, so deleted rows are hidden. Call it after the entity types are configured;
    /// other filters of the application keep working next to it, and
    /// <c>IgnoreQueryFilters()</c> shows the deleted rows again.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <returns>The same model builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="modelBuilder"/> is null.</exception>
    public static ModelBuilder UseSoftDeleteFilters(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        var clrTypes = modelBuilder.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && !t.IsOwned() && typeof(ISoftDeletable).IsAssignableFrom(t.ClrType))
            .Select(t => t.ClrType)
            .ToList();

        foreach (var clrType in clrTypes)
        {
            var parameter = Expression.Parameter(clrType, "e");
            var body = Expression.Not(Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted)));
            modelBuilder.Entity(clrType).HasQueryFilter(SoftDeleteFilter.Name, Expression.Lambda(body, parameter));
        }

        return modelBuilder;
    }

    /// <summary>Configures <see cref="AuditEntry"/> as the table <c>AuditEntries</c>, the target of the change log.</summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <returns>The same model builder.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="modelBuilder"/> is null.</exception>
    public static ModelBuilder UseAuditLog(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.ToTable("AuditEntries");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EntityName).HasMaxLength(256).IsRequired();
            entity.Property(e => e.Key).HasMaxLength(256).IsRequired();
            entity.Property(e => e.Action).HasMaxLength(32).IsRequired();
            entity.Property(e => e.User).HasMaxLength(256).IsRequired();
            entity.Property(e => e.Changes).IsRequired();
            entity.HasIndex(e => new { e.EntityName, e.Key });
        });
        return modelBuilder;
    }
}
