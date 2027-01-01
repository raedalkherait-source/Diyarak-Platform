using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Listing;

/// <summary>
/// A photo attached to a Listing, or to an off-plan project (ADR-0209). The binary content lives in external storage under
/// <see cref="StorageKey"/>; the aggregate holds only immutable metadata and display position.
/// </summary>
public sealed class ListingPhoto : AggregateRoot<Guid>
{
    public const long MaximumSizeBytes = 10 * 1024 * 1024;

    public const int MaximumPhotosPerListing = 30;

    /// <summary>
    /// Most pixels a JPEG or WebP photo may have. Resizing decodes these formats at a fraction of
    /// their size, so even this many cost little memory (ADR-0104).
    /// </summary>
    public const long MaximumPixels = 50_000_000;

    /// <summary>
    /// Most pixels a PNG photo may have (4000 × 3000). Resizing decodes PNG whole, at about 3 bytes
    /// a pixel, and a PNG of a few hundred kilobytes can hold hundreds of megapixels (ADR-0104).
    /// </summary>
    public const long MaximumPngPixels = 12_000_000;

    public static long MaximumPixelsFor(ListingPhotoFormat format) =>
        format == ListingPhotoFormat.Png ? MaximumPngPixels : MaximumPixels;

    public ListingPhoto(
        Guid id,
        Guid listingId,
        string storageKey,
        ListingPhotoFormat format,
        long sizeBytes,
        int position,
        DateTimeOffset uploadedAt,
        long? fingerprint = null)
        : base(id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Photo identifier cannot be empty.", nameof(id));

        if (listingId == Guid.Empty)
            throw new ArgumentException("Listing identifier cannot be empty.", nameof(listingId));

        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);

        if (!Enum.IsDefined(format))
            throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported photo format.");

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sizeBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sizeBytes, MaximumSizeBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(position, MaximumPhotosPerListing);

        ListingId = listingId;
        StorageKey = storageKey;
        Format = format;
        SizeBytes = sizeBytes;
        Position = position;
        UploadedAt = uploadedAt;
        Fingerprint = fingerprint;
    }

    /// <summary>The Listing, or the project for a photo of a project.</summary>
    public Guid ListingId { get; }

    public string StorageKey { get; }

    public ListingPhotoFormat Format { get; }

    public long SizeBytes { get; }

    /// <summary>
    /// Zero-based display order; the first photo is the cover. Reordering and deleting keep
    /// positions contiguous from <c>0</c> (ADR-0099).
    /// </summary>
    public int Position { get; }

    public DateTimeOffset UploadedAt { get; }

    /// <summary>
    /// 64 bits that say how the photo looks, and stay almost the same when it is made smaller or compressed again (ADR-0313).
    /// <c>null</c> for a plain surface, and when whoever sent it gave none.
    /// </summary>
    public long? Fingerprint { get; }

    public static string CreateStorageKey(Guid listingId, Guid photoId, ListingPhotoFormat format) =>
        $"listings/{listingId:N}/{photoId:N}.{format.ToFileExtension()}";

    public static string CreateProjectStorageKey(Guid projectId, Guid photoId, ListingPhotoFormat format) =>
        $"projects/{projectId:N}/{photoId:N}.{format.ToFileExtension()}";

    public static string CreateContractorStorageKey(Guid contractorId, Guid photoId, ListingPhotoFormat format) =>
        $"contractors/{contractorId:N}/{photoId:N}.{format.ToFileExtension()}";
}
