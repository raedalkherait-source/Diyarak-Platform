namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>A photo of a listing or a project. Each kind has a table of its own, so that neither can be reached through the other (ADR-0209).</summary>
internal abstract class MarketPhotoRecord
{
    public Guid Id { get; set; }

    /// <summary>The listing, or the project.</summary>
    public Guid ListingId { get; set; }

    public string StorageKey { get; set; } = string.Empty;

    public int Format { get; set; }

    public long SizeBytes { get; set; }

    public int Position { get; set; }

    public DateTimeOffset UploadedAt { get; set; }

    /// <summary>Kept for the photos of listings only (ADR-0313).</summary>
    public long? Fingerprint { get; set; }
}
