using Xunit;

namespace Diyarak.Platform.Listing.Tests;

public sealed class ExpandedListingSubjectReferenceTests
{
    [Fact]
    public void Null_subject_type_throws()
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            new ListingSubjectReference(Guid.NewGuid(), null!));
    }

    [Fact]
    public void Different_subject_id_means_inequality()
    {
        var a = new ListingSubjectReference(Guid.NewGuid(), "market.property");
        var b = new ListingSubjectReference(Guid.NewGuid(), "market.property");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Different_subject_type_means_inequality()
    {
        Guid id = Guid.NewGuid();
        var a = new ListingSubjectReference(id, "market.property");
        var b = new ListingSubjectReference(id, "market.other");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Empty_guid_is_accepted()
    {
        var reference = new ListingSubjectReference(Guid.Empty, "market.property");
        Assert.Equal(Guid.Empty, reference.SubjectId);
    }

    [Fact]
    public void GetHashCode_matches_for_equal_references()
    {
        Guid id = Guid.NewGuid();
        var a = new ListingSubjectReference(id, "market.property");
        var b = new ListingSubjectReference(id, "market.property");
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }
}
