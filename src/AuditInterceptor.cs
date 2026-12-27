using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Trysac.EfcoreAuditInterceptors;

/// <summary>
/// Stamps <see cref="IAuditable"/> entities on save and, when <see cref="AuditOptions.WriteChangeLog"/> is set,
/// adds one <see cref="AuditEntry"/> per changed entity to the same save, so both commit in one transaction.
/// Register <see cref="SoftDeleteInterceptor"/> before this interceptor so a soft delete also stamps the update fields.
/// </summary>
public sealed class AuditInterceptor : SaveChangesInterceptor
{
    private const int MaxColumnLength = 256;
    private static readonly JsonSerializerOptions JsonOptions = new();

    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly AuditOptions _options;
    private readonly ConditionalWeakTable<DbContext, List<AuditEntry>> _pending = new();

    /// <summary>Initializes a new instance of the <see cref="AuditInterceptor"/> class.</summary>
    /// <param name="currentUser">The source of the user name.</param>
    /// <param name="timeProvider">The clock; <see cref="TimeProvider.System"/> when null.</param>
    /// <param name="options">The options; defaults when null.</param>
    /// <exception cref="ArgumentNullException"><paramref name="currentUser"/> is null.</exception>
    /// <exception cref="AuditException">The options are invalid (code <c>invalid_options</c>).</exception>
    public AuditInterceptor(ICurrentUser currentUser, TimeProvider? timeProvider = null, AuditOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(currentUser);
        _currentUser = currentUser;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _options = options ?? new AuditOptions();
        if (_options.MaxValueLength < 1)
        {
            throw new AuditException("invalid_options", "AuditOptions.MaxValueLength must be at least 1.");
        }

        if (string.IsNullOrWhiteSpace(_options.SystemUser))
        {
            throw new AuditException("invalid_options", "AuditOptions.SystemUser must not be blank.");
        }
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

    /// <inheritdoc />
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Release(eventData.Context);
        return result;
    }

    /// <inheritdoc />
    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Release(eventData.Context);
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc />
    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Release(eventData.Context);
    }

    /// <inheritdoc />
    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Release(eventData.Context);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override void SaveChangesCanceled(DbContextEventData eventData)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Release(eventData.Context);
    }

    /// <inheritdoc />
    public override Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Release(eventData.Context);
        return Task.CompletedTask;
    }

    private static void StampAuditFields(EntityEntry entry, DateTimeOffset now, string user)
    {
        if (entry.State == EntityState.Added)
        {
            entry.Property(nameof(IAuditable.CreatedAt)).CurrentValue = now;
            entry.Property(nameof(IAuditable.CreatedBy)).CurrentValue = user;
        }
        else if (entry.State == EntityState.Modified)
        {
            entry.Property(nameof(IAuditable.CreatedAt)).IsModified = false;
            entry.Property(nameof(IAuditable.CreatedBy)).IsModified = false;
            entry.Property(nameof(IAuditable.UpdatedAt)).CurrentValue = now;
            entry.Property(nameof(IAuditable.UpdatedBy)).CurrentValue = user;
        }
    }

    private static bool IsIgnored(PropertyEntry property)
    {
        var metadata = property.Metadata;
        return (metadata.PropertyInfo is { } info && info.IsDefined(typeof(AuditIgnoreAttribute), inherit: true))
            || (metadata.FieldInfo is { } field && field.IsDefined(typeof(AuditIgnoreAttribute), inherit: true));
    }

    private static string ActionFor(EntityEntry entry)
    {
        if (entry.State == EntityState.Added)
        {
            return AuditActions.Insert;
        }

        if (entry.State == EntityState.Deleted)
        {
            return AuditActions.Delete;
        }

        if (entry.Entity is ISoftDeletable)
        {
            var flag = entry.Property(nameof(ISoftDeletable.IsDeleted));
            if (flag.IsModified && flag.OriginalValue is false && flag.CurrentValue is true)
            {
                return AuditActions.Delete;
            }

            if (flag.IsModified && flag.OriginalValue is true && flag.CurrentValue is false)
            {
                return AuditActions.Restore;
            }
        }

        return AuditActions.Update;
    }

    private static string BuildKey(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        if (key is null)
        {
            return string.Empty;
        }

        var parts = new List<string>();
        foreach (var keyProperty in key.Properties)
        {
            var property = entry.Property(keyProperty.Name);
            parts.Add(property.IsTemporary
                ? AuditEntry.GeneratedKeyPlaceholder
                : Convert.ToString(property.CurrentValue, CultureInfo.InvariantCulture) ?? string.Empty);
        }

        return Truncate(string.Join(',', parts), MaxColumnLength);
    }

    private static string Truncate(string text, int max)
    {
        if (text.Length <= max)
        {
            return text;
        }

        var length = max;
        if (length > 0 && char.IsHighSurrogate(text[length - 1]))
        {
            length--;
        }

        return text[..length];
    }

    private string ResolveUser()
    {
        var name = _currentUser.UserName;
        return Truncate(string.IsNullOrWhiteSpace(name) ? _options.SystemUser : name, MaxColumnLength);
    }

    private void Apply(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        context.ChangeTracker.DetectChanges();
        var now = _timeProvider.GetUtcNow();
        var user = ResolveUser();
        var entries = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        foreach (var entry in entries)
        {
            if (entry.Entity is IAuditable)
            {
                StampAuditFields(entry, now, user);
            }
        }

        if (!_options.WriteChangeLog)
        {
            return;
        }

        if (context.Model.FindEntityType(typeof(AuditEntry)) is null)
        {
            throw new AuditException(
                "audit_log_not_in_model",
                "WriteChangeLog is enabled but AuditEntry is not in the model; call modelBuilder.UseAuditLog().");
        }

        var written = new List<AuditEntry>();
        foreach (var entry in entries)
        {
            if (entry.Entity is AuditEntry)
            {
                continue;
            }

            var log = BuildEntry(entry, now, user);
            if (log is not null)
            {
                written.Add(log);
            }
        }

        foreach (var log in written)
        {
            context.Add(log);
        }

        _pending.AddOrUpdate(context, written);
    }

    private AuditEntry? BuildEntry(EntityEntry entry, DateTimeOffset now, string user)
    {
        if (entry.State == EntityState.Modified && !entry.Properties.Any(p => p.IsModified))
        {
            return null;
        }

        return new AuditEntry
        {
            EntityName = Truncate(entry.Metadata.ClrType.Name, MaxColumnLength),
            Key = BuildKey(entry),
            Action = ActionFor(entry),
            Changes = WriteChanges(entry),
            User = user,
            OccurredAt = now,
        };
    }

    private string WriteChanges(EntityEntry entry)
    {
        var state = entry.State;
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var property in entry.Properties)
            {
                if (IsIgnored(property))
                {
                    continue;
                }

                object? oldValue = null;
                object? newValue = null;
                if (state == EntityState.Added)
                {
                    newValue = property.IsTemporary ? null : property.CurrentValue;
                    if (newValue is null)
                    {
                        continue;
                    }
                }
                else if (state == EntityState.Deleted)
                {
                    oldValue = property.OriginalValue;
                }
                else
                {
                    if (!property.IsModified)
                    {
                        continue;
                    }

                    oldValue = property.OriginalValue;
                    newValue = property.CurrentValue;
                    if (object.Equals(oldValue, newValue))
                    {
                        continue;
                    }
                }

                writer.WriteStartObject(property.Metadata.Name);
                writer.WritePropertyName("old");
                WriteValue(writer, oldValue);
                writer.WritePropertyName("new");
                WriteValue(writer, newValue);
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private void WriteValue(Utf8JsonWriter writer, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case string text:
                writer.WriteStringValue(Truncate(text, _options.MaxValueLength));
                break;
            case byte[] bytes:
                writer.WriteStringValue(string.Create(CultureInfo.InvariantCulture, $"<binary {bytes.Length} bytes>"));
                break;
            default:
                JsonSerializer.Serialize(writer, value, value.GetType(), JsonOptions);
                break;
        }
    }

    private void Release(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        if (_pending.TryGetValue(context, out var entries))
        {
            foreach (var entry in entries)
            {
                context.Entry(entry).State = EntityState.Detached;
            }

            _pending.Remove(context);
        }
    }
}
