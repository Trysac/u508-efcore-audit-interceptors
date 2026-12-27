using Xunit;

namespace Trysac.EfcoreAuditInterceptors.Tests;

/// <summary>Tests of options, errors and argument checks.</summary>
public sealed class OptionsAndErrorsTests
{
    [Fact]
    public void OptionsHaveSafeDefaults()
    {
        var options = new AuditOptions();
        Assert.False(options.WriteChangeLog);
        Assert.Equal(4096, options.MaxValueLength);
        Assert.Equal("system", options.SystemUser);
    }

    [Fact]
    public void TheExceptionKeepsCodeMessageAndCause()
    {
        var cause = new InvalidOperationException("cause");
        Assert.Equal(AuditException.DefaultCode, new AuditException().Code);
        Assert.Equal("custom", new AuditException("custom").Message);
        Assert.Equal(AuditException.DefaultCode, new AuditException("custom").Code);
        Assert.Same(cause, new AuditException("custom", cause).InnerException);
        var coded = new AuditException("my_code", "text");
        Assert.Equal("my_code", coded.Code);
        Assert.Equal("text", coded.Message);
    }

    [Fact]
    public void TheInterceptorRejectsAMissingUserSource()
    {
        Assert.Throws<ArgumentNullException>(() => new AuditInterceptor(null!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void TheInterceptorRejectsANonPositiveValueLength(int length)
    {
        var error = Assert.Throws<AuditException>(
            () => new AuditInterceptor(new FakeUser("alice"), null, new AuditOptions { MaxValueLength = length }));
        Assert.Equal("invalid_options", error.Code);
    }

    [Fact]
    public void TheInterceptorRejectsABlankSystemUser()
    {
        var error = Assert.Throws<AuditException>(
            () => new AuditInterceptor(new FakeUser("alice"), null, new AuditOptions { SystemUser = "  " }));
        Assert.Equal("invalid_options", error.Code);
    }

    [Fact]
    public void TheModelBuilderExtensionsRejectNull()
    {
        Assert.Throws<ArgumentNullException>(() => AuditModelBuilderExtensions.UseSoftDeleteFilters(null!));
        Assert.Throws<ArgumentNullException>(() => AuditModelBuilderExtensions.UseAuditLog(null!));
    }

    [Fact]
    public void TheFilterNameIsStable()
    {
        Assert.Equal("soft-delete", SoftDeleteFilter.Name);
    }

    [Fact]
    public void AuditEntriesAreNotSoftDeletedByTheFilter()
    {
        using var db = new TestDb(writeChangeLog: true);
        db.AddDocs(2);
        using var context = db.CreateContext();
        var logs = context.AuditEntries.Count();
        Assert.Equal(2, logs);
    }
}
