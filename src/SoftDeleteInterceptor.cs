using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Trysac.EfcoreAuditInterceptors;

/// <summary>
/// Turns the removal of an <see cref="ISoftDeletable"/> entity into an UPDATE that sets
/// <see cref="ISoftDeletable.IsDeleted"/> and <see cref="ISoftDeletable.DeletedAt"/>.
/// Removing an entity that is already deleted changes nothing.
/// </summary>
public sealed class SoftDeleteInterceptor : SaveChangesInterceptor
{
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="SoftDeleteInterceptor"/> class.</summary>
    /// <param name="timeProvider">The clock; <see cref="TimeProvider.System"/> when null.</param>
    public SoftDeleteInterceptor(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Apply(eventData.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Apply(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Apply(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var deleted = context.ChangeTracker.Entries<ISoftDeletable>()
            .Where(e => e.State == EntityState.Deleted)
            .ToList();
        if (deleted.Count == 0)
        {
            return;
        }

        var now = _timeProvider.GetUtcNow();
        foreach (var entry in deleted)
        {
            var alreadyDeleted = entry.Entity.IsDeleted;
            entry.State = EntityState.Unchanged;
            if (alreadyDeleted)
            {
                continue;
            }

            entry.Property(nameof(ISoftDeletable.IsDeleted)).CurrentValue = true;
            entry.Property(nameof(ISoftDeletable.DeletedAt)).CurrentValue = now;
        }
    }
}
