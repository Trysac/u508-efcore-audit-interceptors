using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Trysac.EfcoreAuditInterceptors.Tests;

/// <summary>Test entity with audit fields and soft delete.</summary>
public sealed class Doc : IAuditable, ISoftDeletable
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    [AuditIgnore]
    public string PasswordHash { get; set; } = string.Empty;

    public int TenantId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = string.Empty;

    public DateTimeOffset? UpdatedAt { get; set; }

    public string? UpdatedBy { get; set; }

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }
}

/// <summary>Test entity with a database generated key and no opt-in interface.</summary>
public sealed class Note
{
    public int Id { get; set; }

    public string Body { get; set; } = string.Empty;
}

/// <summary>Context with a tenant filter next to the soft delete filter.</summary>
public sealed class TestDbContext : DbContext
{
    private readonly int? _tenantId;

    public TestDbContext(DbContextOptions<TestDbContext> options, int? tenantId = null)
        : base(options)
    {
        _tenantId = tenantId;
    }

    public DbSet<Doc> Docs => Set<Doc>();

    public DbSet<Note> Notes => Set<Note>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Doc>().Property(d => d.Id).ValueGeneratedNever();
        modelBuilder.Entity<Doc>().HasQueryFilter("tenant", d => _tenantId == null || d.TenantId == _tenantId);
        modelBuilder.UseAuditLog();
        modelBuilder.UseSoftDeleteFilters();
    }
}

/// <summary>Context whose model has no <see cref="AuditEntry"/>.</summary>
public sealed class PlainDbContext(DbContextOptions<PlainDbContext> options) : DbContext(options)
{
    public DbSet<Doc> Docs => Set<Doc>();
}

/// <summary>A clock that returns a settable instant.</summary>
public sealed class FixedTimeProvider : TimeProvider
{
    public FixedTimeProvider(DateTimeOffset now)
    {
        Now = now;
    }

    public DateTimeOffset Now { get; set; }

    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Records the SQL text of every executed command.</summary>
public sealed class SqlCapture : DbCommandInterceptor
{
    public List<string> Commands { get; } = [];

    public override InterceptionResult<int> NonQueryExecuting(
        System.Data.Common.DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result)
    {
        Commands.Add(command.CommandText);
        return result;
    }

    public override InterceptionResult<System.Data.Common.DbDataReader> ReaderExecuting(
        System.Data.Common.DbCommand command,
        CommandEventData eventData,
        InterceptionResult<System.Data.Common.DbDataReader> result)
    {
        Commands.Add(command.CommandText);
        return result;
    }
}

/// <summary>A settable current user.</summary>
public sealed class FakeUser : ICurrentUser
{
    public FakeUser(string? userName)
    {
        UserName = userName;
    }

    public string? UserName { get; set; }
}

/// <summary>Small helpers shared by the tests.</summary>
public static class TestHelpers
{
    public static int SaveViaAsync(DbContext context, CancellationToken cancellationToken = default)
    {
        return context.SaveChangesAsync(cancellationToken).GetAwaiter().GetResult();
    }

    public static JsonElement ParseChanges(AuditEntry entry)
    {
        using var document = JsonDocument.Parse(entry.Changes);
        return document.RootElement.Clone();
    }
}

/// <summary>A real in-memory SQLite database behind an open connection, with both interceptors installed.</summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly SoftDeleteInterceptor _softDelete;
    private readonly AuditInterceptor _audit;
    private readonly bool _auditFirst;

    public TestDb(bool writeChangeLog = false, bool auditFirst = false, int maxValueLength = 4096)
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _auditFirst = auditFirst;
        Clock = new FixedTimeProvider(T0);
        User = new FakeUser("alice");
        _softDelete = new SoftDeleteInterceptor(Clock);
        _audit = new AuditInterceptor(
            User,
            Clock,
            new AuditOptions { WriteChangeLog = writeChangeLog, MaxValueLength = maxValueLength });
        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public static DateTimeOffset T0 { get; } = new(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);

    public static DateTimeOffset T1 { get; } = new(2025, 6, 7, 8, 9, 10, TimeSpan.Zero);

    public FixedTimeProvider Clock { get; }

    public FakeUser User { get; }

    public SqlCapture Sql { get; } = new();

    public TestDbContext CreateContext(int? tenantId = null)
    {
        var builder = new DbContextOptionsBuilder<TestDbContext>()
            .AddInterceptors(Sql)
            .UseSqlite(_connection)
            .ConfigureWarnings(w => w.Ignore(CoreEventId.ManyServiceProvidersCreatedWarning));
        if (_auditFirst)
        {
            builder.AddInterceptors(_audit, _softDelete);
        }
        else
        {
            builder.AddInterceptors(_softDelete, _audit);
        }

        return new TestDbContext(builder.Options, tenantId);
    }

    public void AddDocs(int count, int tenantId = 0)
    {
        using var context = CreateContext();
        for (var id = 1; id <= count; id++)
        {
            context.Docs.Add(new Doc { Id = id, Title = "doc" + id, TenantId = tenantId });
        }

        context.SaveChanges();
    }

    public void SoftDelete(int id)
    {
        using var context = CreateContext();
        var doc = context.Docs.Single(d => d.Id == id);
        context.Docs.Remove(doc);
        context.SaveChanges();
    }

    public List<AuditEntry> ReadAuditEntries()
    {
        using var context = CreateContext();
        return context.AuditEntries.OrderBy(a => a.Id).ToList();
    }

    public long RawDocCount()
    {
        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Docs";
        return (long)command.ExecuteScalar()!;
    }

    public long RawAuditCount()
    {
        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM AuditEntries";
        return (long)command.ExecuteScalar()!;
    }

    public bool RawIsDeleted(int id)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT IsDeleted FROM Docs WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        return (long)command.ExecuteScalar()! == 1;
    }

    public bool RawDeletedAtIsNull(int id)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT DeletedAt FROM Docs WHERE Id = $id";
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteScalar() is DBNull;
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
