using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Trysac.EfcoreAuditInterceptors.Tests;

/// <summary>Runs the README example as written.</summary>
public sealed class ReadmeExampleTests
{
    [Fact]
    public void TheReadmeExampleRuns()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var user = new FakeUser("alice");
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(
                new SoftDeleteInterceptor(),
                new AuditInterceptor(user, TimeProvider.System, new AuditOptions { WriteChangeLog = true }))
            .Options;

        using var db = new TestDbContext(options);
        db.Database.EnsureCreated();
        db.Docs.Add(new Doc { Id = 1, Title = "hello" });
        db.SaveChanges();
        db.Docs.Remove(db.Docs.Single());
        db.SaveChanges();

        var visible = db.Docs.Count();
        var all = db.Docs.IgnoreQueryFilters().Count();
        var logs = db.AuditEntries.Count();
        Assert.Equal(0, visible);
        Assert.Equal(1, all);
        Assert.Equal(2, logs);
    }
}
