using FsCheck.Xunit;
using Microsoft.EntityFrameworkCore;

namespace Trysac.EfcoreAuditInterceptors.Tests;

/// <summary>Property tests of the soft delete invariants.</summary>
public sealed class SoftDeletePropertyTests
{
    [Property(MaxTest = 20)]
    public bool VisibleAndTotalCountsHold(byte total, byte deleted)
    {
        var count = total % 8;
        var removed = deleted % (count + 1);
        using var db = new TestDb();
        db.AddDocs(count);
        using (var context = db.CreateContext())
        {
            foreach (var doc in context.Docs.OrderBy(d => d.Id).Take(removed).ToList())
            {
                context.Docs.Remove(doc);
            }

            context.SaveChanges();
        }

        using var read = db.CreateContext();
        return read.Docs.Count() == count - removed
            && read.Docs.IgnoreQueryFilters().Count() == count
            && db.RawDocCount() == count;
    }
}
