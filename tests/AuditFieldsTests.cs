using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Trysac.EfcoreAuditInterceptors.Tests;

/// <summary>Tests of the audit fields and of the sync/async equivalence.</summary>
public sealed class AuditFieldsTests
{
    [Fact]
    public void InsertSetsCreatedAtAndCreatedBy()
    {
        using var db = new TestDb();
        using (var context = db.CreateContext())
        {
            context.Docs.Add(new Doc { Id = 1, Title = "first" });
            context.SaveChanges();
        }

        using var read = db.CreateContext();
        var doc = read.Docs.Single();
        Assert.Equal(TestDb.T0, doc.CreatedAt);
        Assert.Equal("alice", doc.CreatedBy);
        Assert.Null(doc.UpdatedAt);
        Assert.Null(doc.UpdatedBy);
    }

    [Fact]
    public void UpdateChangesOnlyUpdatedAtAndUpdatedBy()
    {
        using var db = new TestDb();
        db.AddDocs(1);
        db.Clock.Now = TestDb.T1;
        db.User.UserName = "bob";
        using (var context = db.CreateContext())
        {
            var doc = context.Docs.Single();
            doc.Title = "changed";
            doc.CreatedBy = "mallory";
            context.SaveChanges();
        }

        using var read = db.CreateContext();
        var stored = read.Docs.Single();
        Assert.Equal("changed", stored.Title);
        Assert.Equal(TestDb.T0, stored.CreatedAt);
        Assert.Equal("alice", stored.CreatedBy);
        Assert.Equal(TestDb.T1, stored.UpdatedAt);
        Assert.Equal("bob", stored.UpdatedBy);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ANullOrBlankUserIsStoredAsSystem(string? userName)
    {
        using var db = new TestDb();
        db.User.UserName = userName;
        db.AddDocs(1);
        db.User.UserName = null;
        db.Clock.Now = TestDb.T1;
        using (var context = db.CreateContext())
        {
            context.Docs.Single().Title = "changed";
            context.SaveChanges();
        }

        using var read = db.CreateContext();
        var doc = read.Docs.Single();
        Assert.Equal("system", doc.CreatedBy);
        Assert.Equal("system", doc.UpdatedBy);
    }

    [Fact]
    public void TheTimeComesFromTheInjectedTimeProvider()
    {
        using var db = new TestDb();
        db.Clock.Now = TestDb.T1;
        db.AddDocs(1);
        using var read = db.CreateContext();
        Assert.Equal(TestDb.T1, read.Docs.Single().CreatedAt);
    }

    [Fact]
    public void SaveChangesAndSaveChangesAsyncGiveTheSameResult()
    {
        var sync = RunScenario(useAsync: false);
        var async = RunScenario(useAsync: true);
        Assert.Equal(sync, async);
        Assert.Contains("\"Action\":\"Delete\"", async);
        Assert.Contains("\"Action\":\"Insert\"", async);
        Assert.Contains("\"Action\":\"Update\"", async);
    }

    private static string RunScenario(bool useAsync)
    {
        using var db = new TestDb(writeChangeLog: true);
        using (var context = db.CreateContext())
        {
            context.Docs.Add(new Doc { Id = 1, Title = "one", PasswordHash = "h1" });
            context.Docs.Add(new Doc { Id = 2, Title = "two", PasswordHash = "h2" });
            Commit(context, useAsync);
        }

        db.Clock.Now = TestDb.T1;
        using (var context = db.CreateContext())
        {
            context.Docs.Single(d => d.Id == 1).Title = "uno";
            Commit(context, useAsync);
        }

        using (var context = db.CreateContext())
        {
            var target = context.Docs.Single(d => d.Id == 2);
            context.Docs.Remove(target);
            Commit(context, useAsync);
        }

        using var read = db.CreateContext();
        var docs = read.Docs.IgnoreQueryFilters().OrderBy(d => d.Id).ToList();
        var logs = read.AuditEntries
            .OrderBy(a => a.Id)
            .Select(a => new { a.EntityName, a.Key, a.Action, a.Changes })
            .ToList();
        return JsonSerializer.Serialize(new { docs, logs });
    }

    private static void Commit(Microsoft.EntityFrameworkCore.DbContext context, bool useAsync)
    {
        if (useAsync)
        {
            TestHelpers.SaveViaAsync(context);
        }
        else
        {
            context.SaveChanges();
        }
    }
}
