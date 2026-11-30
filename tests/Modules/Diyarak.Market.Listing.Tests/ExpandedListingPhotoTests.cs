using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ExpandedListingPhotoTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void MaximumSizeBytes_is_10MB()
    {
        Assert.Equal(10 * 1024 * 1024, ListingPhoto.MaximumSizeBytes);
    }

    [Fact]
    public void MaximumPhotosPerListing_is_30()
    {
        Assert.Equal(30, ListingPhoto.MaximumPhotosPerListing);
    }

    [Fact]
    public void Accepts_minimum_size_1_byte()
    {
        Guid id = Guid.NewGuid();
        Guid listingId = Guid.NewGuid();
        var photo = new ListingPhoto(id, listingId, "k", ListingPhotoFormat.Jpeg, 1, 0, Now);
        Assert.Equal(1, photo.SizeBytes);
    }

    [Fact]
    public void Accepts_maximum_size()
    {
        Guid id = Guid.NewGuid();
        Guid listingId = Guid.NewGuid();
        var photo = new ListingPhoto(id, listingId, "k", ListingPhotoFormat.Png, ListingPhoto.MaximumSizeBytes, 0, Now);
        Assert.Equal(ListingPhoto.MaximumSizeBytes, photo.SizeBytes);
    }

    [Fact]
    public void Accepts_position_0_cover_photo()
    {
        Guid id = Guid.NewGuid();
        Guid listingId = Guid.NewGuid();
        var photo = new ListingPhoto(id, listingId, "k", ListingPhotoFormat.Webp, 100, 0, Now);
        Assert.Equal(0, photo.Position);
    }

    [Fact]
    public void Accepts_last_valid_position()
    {
        Guid id = Guid.NewGuid();
        Guid listingId = Guid.NewGuid();
        var photo = new ListingPhoto(id, listingId, "k", ListingPhotoFormat.Jpeg, 100, ListingPhoto.MaximumPhotosPerListing - 1, Now);
        Assert.Equal(ListingPhoto.MaximumPhotosPerListing - 1, photo.Position);
    }

    [Theory]
    [InlineData(ListingPhotoFormat.Jpeg, "jpg")]
    [InlineData(ListingPhotoFormat.Png, "png")]
    [InlineData(ListingPhotoFormat.Webp, "webp")]
    public void CreateStorageKey_includes_format_extension(ListingPhotoFormat format, string ext)
    {
        Guid listingId = Guid.NewGuid();
        Guid photoId = Guid.NewGuid();
        string key = ListingPhoto.CreateStorageKey(listingId, photoId, format);
        Assert.Equal($"listings/{listingId:N}/{photoId:N}.{ext}", key);
    }

    [Fact]
    public void Undefined_format_extension_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ((ListingPhotoFormat)99).ToFileExtension());
    }

    [Fact]
    public void Undefined_format_content_type_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ((ListingPhotoFormat)99).ToContentType());
    }
}
