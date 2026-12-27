using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Trysac.EfcoreAuditInterceptors.Tests;

/// <summary>Tests of the change log.</summary>
public sealed class ChangeLogTests
{
    [Fact]
    public void InsertWritesOneEntryWithNewValues()
    {
        using var db = new TestDb(writeChangeLog: true);
        using (var context = db.CreateContext())
        {
            context.Docs.Add(new Doc { Id = 1, Title = "first", PasswordHash = "secret-hash" });
            context.SaveChanges();
        }

        var entry = Assert.Single(db.ReadAuditEntries());
        Assert.Equal("Doc", entry.EntityName);
        Assert.Equal("1", entry.Key);
        Assert.Equal(AuditActions.Insert, entry.Action);
        Assert.Equal("alice", entry.User);
        Assert.Equal(TestDb.T0, entry.OccurredAt);
        var changes = TestHelpers.ParseChanges(entry);
        Assert.Equal("first", changes.GetProperty("Title").GetProperty("new").GetString());
        Assert.Equal(JsonValueKind.Null, changes.GetProperty("Title").GetProperty("old").ValueKind);
        Assert.Equal("alice", changes.GetProperty("CreatedBy").GetProperty("new").GetString());
        Assert.False(changes.TryGetProperty("PasswordHash", out _));
        Assert.DoesNotContain("secret-hash", entry.Changes);
    }

    [Fact]
    public void UpdateWritesOnlyTheChangedPropertiesAndNeverAnIgnoredOne()
    {
        using var db = new TestDb(writeChangeLog: true);
        using (var context = db.CreateContext())
        {
            context.Docs.Add(new Doc { Id = 1, Title = "first", PasswordHash = "secret-hash" });
            context.SaveChanges();
        }

        db.Clock.Now = TestDb.T1;
        db.User.UserName = "bob";
        using (var context = db.CreateContext())
        {
            var doc = context.Docs.Single();
            doc.Title = "second";
            doc.PasswordHash = "other-secret";
            context.SaveChanges();
        }

        var entries = db.ReadAuditEntries();
        var count = entries.Count;
        Assert.Equal(2, count);
        var update = entries[1];
        Assert.Equal(AuditActions.Update, update.Action);
        Assert.Equal("1", update.Key);
        Assert.Equal("bob", update.User);
        var changes = TestHelpers.ParseChanges(update);
        Assert.Equal("first", changes.GetProperty("Title").GetProperty("old").GetString());
        Assert.Equal("second", changes.GetProperty("Title").GetProperty("new").GetString());
        Assert.Equal("bob", changes.GetProperty("UpdatedBy").GetProperty("new").GetString());
        Assert.False(changes.TryGetProperty("PasswordHash", out _));
        Assert.False(changes.TryGetProperty("CreatedAt", out _));
        Assert.False(changes.TryGetProperty("Id", out _));
        Assert.DoesNotContain("secret", update.Changes);
    }

    [Fact]
    public void ChangingOnlyAnIgnoredPropertyStillWritesAnEntryWithoutTheValue()
    {
        using var db = new TestDb(writeChangeLog: true);
        db.AddDocs(1);
        using (var context = db.CreateContext())
        {
            context.Docs.Single().PasswordHash = "new-secret";
            context.SaveChanges();
        }

        var entries = db.ReadAuditEntries();
        var last = entries[^1];
        Assert.Equal(AuditActions.Update, last.Action);
        Assert.DoesNotContain("new-secret", last.Changes);
        Assert.False(TestHelpers.ParseChanges(last).TryGetProperty("PasswordHash", out _));
    }

    [Fact]
    public void SoftDeleteIsLoggedAsDeleteAndRestoreAsRestore()
    {
        using var db = new TestDb(writeChangeLog: true);
        db.AddDocs(1);
        db.Clock.Now = TestDb.T1;
        db.SoftDelete(1);
        using (var context = db.CreateContext())
        {
            context.Restore(context.Docs.IgnoreQueryFilters().Single());
            context.SaveChanges();
        }

        var entries = db.ReadAuditEntries();
        var count = entries.Count;
        Assert.Equal(3, count);
        Assert.Equal(AuditActions.Delete, entries[1].Action);
        var deleted = TestHelpers.ParseChanges(entries[1]);
        Assert.False(deleted.GetProperty("IsDeleted").GetProperty("old").GetBoolean());
        Assert.True(deleted.GetProperty("IsDeleted").GetProperty("new").GetBoolean());
        Assert.Equal(AuditActions.Restore, entries[2].Action);
        var restored = TestHelpers.ParseChanges(entries[2]);
        Assert.True(restored.GetProperty("IsDeleted").GetProperty("old").GetBoolean());
        Assert.False(restored.GetProperty("IsDeleted").GetProperty("new").GetBoolean());
    }

    [Fact]
    public void TheLogIsCorrectWhenTheAuditInterceptorRunsFirst()
    {
        using var db = new TestDb(writeChangeLog: true, auditFirst: true);
        db.AddDocs(1);
        db.SoftDelete(1);

        var entries = db.ReadAuditEntries();
        var count = entries.Count;
        Assert.Equal(2, count);
        Assert.Equal(AuditActions.Delete, entries[1].Action);
        var changes = TestHelpers.ParseChanges(entries[1]);
        Assert.Equal("doc1", changes.GetProperty("Title").GetProperty("old").GetString());
        Assert.False(changes.TryGetProperty("PasswordHash", out _));
        Assert.True(db.RawIsDeleted(1));
        Assert.Equal(1L, db.RawDocCount());
    }

    [Fact]
    public void HardDeleteOfAnEntityWithoutSoftDeleteIsLogged()
    {
        using var db = new TestDb(writeChangeLog: true);
        using (var context = db.CreateContext())
        {
            context.Notes.Add(new Note { Body = "n" });
            context.SaveChanges();
        }

        using (var context = db.CreateContext())
        {
            context.Notes.Remove(context.Notes.Single());
            context.SaveChanges();
        }

        var entries = db.ReadAuditEntries();
        var count = entries.Count;
        Assert.Equal(2, count);
        Assert.Equal(AuditEntry.GeneratedKeyPlaceholder, entries[0].Key);
        Assert.Equal(AuditActions.Insert, entries[0].Action);
        Assert.Equal("Note", entries[0].EntityName);
        Assert.Equal("1", entries[1].Key);
        Assert.Equal(AuditActions.Delete, entries[1].Action);
        Assert.Equal("n", TestHelpers.ParseChanges(entries[1]).GetProperty("Body").GetProperty("old").GetString());
    }

    [Fact]
    public void OneEntryIsWrittenPerChangedEntity()
    {
        using var db = new TestDb(writeChangeLog: true);
        using (var context = db.CreateContext())
        {
            context.Docs.Add(new Doc { Id = 1 });
            context.Docs.Add(new Doc { Id = 2 });
            context.Notes.Add(new Note { Body = "n" });
            context.SaveChanges();
        }

        var entries = db.ReadAuditEntries();
        var total = entries.Count;
        var docs = entries.Count(e => e.EntityName == "Doc");
        var notes = entries.Count(e => e.EntityName == "Note");
        Assert.Equal(3, total);
        Assert.Equal(2, docs);
        Assert.Equal(1, notes);
    }

    [Fact]
    public void WriteChangeLogAddsOneEntryPerSave()
    {
        using var db = new TestDb(writeChangeLog: true);
        db.AddDocs(2);
        Assert.Equal(2L, db.RawAuditCount());
        db.SoftDelete(1);
        Assert.Equal(3L, db.RawAuditCount());
    }

    [Fact]
    public void RemoveBecomesAnUPDATEStatement()
    {
        using var db = new TestDb(writeChangeLog: true);
        db.AddDocs(1);
        db.Sql.Commands.Clear();
        db.SoftDelete(1);
        Assert.Contains(db.Sql.Commands, c => c.Contains("UPDATE \"Docs\"", StringComparison.Ordinal));
        Assert.DoesNotContain(db.Sql.Commands, c => c.Contains("DELETE FROM \"Docs\"", StringComparison.Ordinal));
        Assert.Equal(1L, db.RawDocCount());
        Assert.True(db.RawIsDeleted(1));
    }

    [Fact]
    public void EnabledWriteChangeLogAddsOneAuditEntryPerChangedEntity()
    {
        // AuditOptions.WriteChangeLog = true
        var options = new AuditOptions { WriteChangeLog = true };
        Assert.True(options.WriteChangeLog);
        using var db = new TestDb(writeChangeLog: true);
        db.AddDocs(1);
        Assert.Equal(1L, db.RawAuditCount());
    }

    [Fact]
    public void NothingIsLoggedWhenTheChangeLogIsOff()
    {
        using var db = new TestDb();
        db.AddDocs(2);
        Assert.Equal(0L, db.RawAuditCount());
    }

    [Fact]
    public void AFailedSaveLeavesNoAuditEntry()
    {
        using var db = new TestDb(writeChangeLog: true);
        db.AddDocs(1);
        using var context = db.CreateContext();
        var duplicate = new Doc { Id = 1, Title = "dup" };
        context.Docs.Add(duplicate);
        context.Docs.Add(new Doc { Id = 2, Title = "ok" });

        Assert.Throws<DbUpdateException>(() => context.SaveChanges());

        Assert.Equal(1L, db.RawAuditCount());
        Assert.Empty(context.ChangeTracker.Entries<AuditEntry>());

        context.Entry(duplicate).State = EntityState.Detached;
        context.SaveChanges();
        Assert.Equal(2L, db.RawAuditCount());
    }

    [Fact]
    public void ACanceledSaveLeavesNoPendingAuditEntry()
    {
        using var db = new TestDb(writeChangeLog: true);
        using var context = db.CreateContext();
        context.Docs.Add(new Doc { Id = 1 });
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => TestHelpers.SaveViaAsync(context, cancellation.Token));

        Assert.Empty(context.ChangeTracker.Entries<AuditEntry>());
        Assert.Equal(0L, db.RawAuditCount());
    }

    [Fact]
    public void LongValuesAreTruncatedWithoutSplittingASurrogatePair()
    {
        using var db = new TestDb(writeChangeLog: true, maxValueLength: 10);
        using (var context = db.CreateContext())
        {
            context.Docs.Add(new Doc { Id = 1, Title = new string('x', 50) });
            context.Docs.Add(new Doc { Id = 2, Title = "aaaaaaaaa\U0001F600" });
            context.SaveChanges();
        }

        var entries = db.ReadAuditEntries();
        var first = TestHelpers.ParseChanges(entries.Single(e => e.Key == "1"));
        var second = TestHelpers.ParseChanges(entries.Single(e => e.Key == "2"));
        var firstTitle = first.GetProperty("Title").GetProperty("new").GetString();
        Assert.Equal(new string('x', 10), firstTitle);
        Assert.Equal("aaaaaaaaa", second.GetProperty("Title").GetProperty("new").GetString());
    }

    [Fact]
    public void QuotesAndNewlinesSurviveTheJsonRoundTrip()
    {
        using var db = new TestDb(writeChangeLog: true);
        using (var context = db.CreateContext())
        {
            context.Docs.Add(new Doc { Id = 1, Title = "quote\" and\nline" });
            context.SaveChanges();
        }

        var entry = Assert.Single(db.ReadAuditEntries());
        var title = TestHelpers.ParseChanges(entry).GetProperty("Title").GetProperty("new").GetString();
        Assert.Equal("quote\" and\nline", title);
    }

    [Fact]
    public void EnablingTheLogWithoutTheEntityInTheModelFailsWithATypedError()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<PlainDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(new AuditInterceptor(new FakeUser("alice"), TimeProvider.System, new AuditOptions { WriteChangeLog = true }))
            .Options;
        using var context = new PlainDbContext(options);
        context.Database.EnsureCreated();
        context.Docs.Add(new Doc { Id = 1 });

        var error = Assert.Throws<AuditException>(() => context.SaveChanges());

        Assert.Equal("audit_log_not_in_model", error.Code);
    }
}
