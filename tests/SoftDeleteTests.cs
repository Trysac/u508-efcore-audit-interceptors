using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Trysac.EfcoreAuditInterceptors.Tests;

/// <summary>Tests of soft delete, the named filter and restore.</summary>
public sealed class SoftDeleteTests
{
    private static readonly string[] SoftDeleteKey = [SoftDeleteFilter.Name];
    private static readonly string[] TenantKey = ["tenant"];

    [Fact]
    public void RemoveBecomesAnUpdateAndTheRowStillExists()
    {
        using var db = new TestDb();
        db.AddDocs(1);
        db.Clock.Now = TestDb.T1;
        db.SoftDelete(1);

        Assert.Equal(1L, db.RawDocCount());
        Assert.True(db.RawIsDeleted(1));
        Assert.False(db.RawDeletedAtIsNull(1));

        using var read = db.CreateContext();
        var row = read.Docs.IgnoreQueryFilters().Single();
        Assert.True(row.IsDeleted);
        Assert.Equal(TestDb.T1, row.DeletedAt);
        Assert.Equal(TestDb.T0, row.CreatedAt);
    }

    [Fact(DisplayName = "soft deleted rows are hidden")]
    public void SoftDeletedRowsAreHidden()
    {
        using var db = new TestDb();
        db.AddDocs(3);
        db.SoftDelete(2);

        using var read = db.CreateContext();
        var visible = read.Docs.Count();
        var all = read.Docs.IgnoreQueryFilters().Count();
        Assert.Equal(2, visible);
        Assert.Equal(3, all);
    }

    [Fact]
    public void TheFilterIsNamedAndWorksWithAnotherFilter()
    {
        using var db = new TestDb();
        using (var context = db.CreateContext())
        {
            context.Docs.Add(new Doc { Id = 1, TenantId = 1 });
            context.Docs.Add(new Doc { Id = 2, TenantId = 1 });
            context.Docs.Add(new Doc { Id = 3, TenantId = 2 });
            context.SaveChanges();
        }

        db.SoftDelete(2);

        using var tenantOne = db.CreateContext(tenantId: 1);
        var visible = tenantOne.Docs.Count();
        var withDeleted = tenantOne.Docs.IgnoreQueryFilters(SoftDeleteKey).Count();
        var withOtherTenants = tenantOne.Docs.IgnoreQueryFilters(TenantKey).Count();
        var everything = tenantOne.Docs.IgnoreQueryFilters().Count();
        Assert.Equal(1, visible);
        Assert.Equal(2, withDeleted);
        Assert.Equal(2, withOtherTenants);
        Assert.Equal(3, everything);

        using var tenantTwo = db.CreateContext(tenantId: 2);
        var other = tenantTwo.Docs.Count();
        Assert.Equal(1, other);
    }

    [Fact]
    public void RestoreClearsTheFlagAfterTheNextSave()
    {
        using var db = new TestDb();
        db.AddDocs(1);
        db.SoftDelete(1);

        using (var context = db.CreateContext())
        {
            var doc = context.Docs.IgnoreQueryFilters().Single();
            context.Restore(doc);
            Assert.False(doc.IsDeleted);
            Assert.Null(doc.DeletedAt);
            context.SaveChanges();
        }

        Assert.False(db.RawIsDeleted(1));
        Assert.True(db.RawDeletedAtIsNull(1));
        using var read = db.CreateContext();
        var visible = read.Docs.Count();
        Assert.Equal(1, visible);
    }

    [Fact]
    public void RestoreWorksOnADetachedEntity()
    {
        using var db = new TestDb();
        db.AddDocs(1);
        db.SoftDelete(1);

        using (var context = db.CreateContext())
        {
            var detached = new Doc { Id = 1, IsDeleted = true, DeletedAt = TestDb.T0 };
            context.Restore(detached);
            context.SaveChanges();
        }

        Assert.False(db.RawIsDeleted(1));
        Assert.True(db.RawDeletedAtIsNull(1));
        using var read = db.CreateContext();
        Assert.Equal("doc1", read.Docs.Single().Title);
    }

    [Fact]
    public void RestoreAfterRemoveInTheSameUnitOfWorkKeepsTheRow()
    {
        using var db = new TestDb();
        db.AddDocs(1);
        using (var context = db.CreateContext())
        {
            var doc = context.Docs.Single();
            context.Docs.Remove(doc);
            context.Restore(doc);
            context.SaveChanges();
        }

        Assert.False(db.RawIsDeleted(1));
        Assert.Equal(1L, db.RawDocCount());
    }

    [Fact]
    public void RestoreOnAnAddedEntityOnlySetsTheValues()
    {
        using var db = new TestDb();
        using (var context = db.CreateContext())
        {
            var doc = new Doc { Id = 5, IsDeleted = true, DeletedAt = TestDb.T0 };
            context.Docs.Add(doc);
            context.Restore(doc);
            context.SaveChanges();
        }

        Assert.False(db.RawIsDeleted(5));
        Assert.True(db.RawDeletedAtIsNull(5));
    }

    [Fact]
    public void RemovingAnAlreadyDeletedEntityKeepsTheFirstDeletedAt()
    {
        using var db = new TestDb();
        db.AddDocs(1);
        db.Clock.Now = TestDb.T1;
        db.SoftDelete(1);
        db.Clock.Now = TestDb.T1.AddDays(1);
        using (var context = db.CreateContext())
        {
            var doc = context.Docs.IgnoreQueryFilters().Single();
            context.Docs.Remove(doc);
            context.SaveChanges();
        }

        using var read = db.CreateContext();
        Assert.Equal(TestDb.T1, read.Docs.IgnoreQueryFilters().Single().DeletedAt);
        Assert.Equal(1L, db.RawDocCount());
    }

    [Fact]
    public void AnEntityWithoutTheInterfaceIsStillHardDeleted()
    {
        using var db = new TestDb();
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

        using var read = db.CreateContext();
        var notes = read.Notes.Count();
        Assert.Equal(0, notes);
    }

    [Fact]
    public void RestoreRejectsNullArguments()
    {
        using var db = new TestDb();
        using var context = db.CreateContext();
        Assert.Throws<ArgumentNullException>(() => context.Restore<Doc>(null!));
        Assert.Throws<ArgumentNullException>(() => SoftDeleteContextExtensions.Restore(null!, new Doc()));
    }
}
