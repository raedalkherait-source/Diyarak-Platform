using System.Buffers.Binary;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

/// <summary>
/// The sanitizer reads dimensions from headers without decoding pixels, so the 40 × 24 fixtures
/// with edited headers exercise exactly what an upload of that declared size would (ADR-0104).
/// </summary>
public sealed class ListingPhotoPixelLimitTests
{
    [Theory]
    // JPEG and WebP: up to 50 megapixels.
    [InlineData("jpeg", 8000u, 6250u, true)]
    [InlineData("jpeg", 8000u, 6251u, false)]
    [InlineData("jpeg", 65535u, 65535u, false)]
    [InlineData("webp-extended", 8000u, 6250u, true)]
    [InlineData("webp-extended", 8000u, 6251u, false)]
    [InlineData("webp-lossy", 16383u, 3051u, true)]
    [InlineData("webp-lossy", 16383u, 3053u, false)]
    [InlineData("webp-lossless", 7071u, 7071u, true)]
    [InlineData("webp-lossless", 7072u, 7071u, false)]
    // PNG: up to 12 megapixels, so a 50-megapixel PNG is refused where a JPEG is not.
    [InlineData("png", 4000u, 3000u, true)]
    [InlineData("png", 4000u, 3001u, false)]
    [InlineData("png", 8000u, 6250u, false)]
    [InlineData("png", 16000u, 10000u, false)]
    public void Photos_are_refused_above_the_pixel_limit_of_their_format(
        string kind, uint width, uint height, bool accepted)
    {
        byte[] photo = WithSize(kind, width, height);

        ListingPhotoSanitizeStatus status = ListingPhotoSanitizer.Sanitize(photo, out _, out byte[] sanitized);

        Assert.Equal(accepted ? ListingPhotoSanitizeStatus.Sanitized : ListingPhotoSanitizeStatus.TooManyPixels, status);
        Assert.Equal(accepted, sanitized.Length > 0);
    }

    [Theory]
    [InlineData("jpeg", 0u, 24u)]
    [InlineData("jpeg", 40u, 0u)]
    [InlineData("png", 0u, 24u)]
    [InlineData("webp-lossy", 40u, 0u)]
    public void Photos_declaring_no_width_or_height_are_malformed(string kind, uint width, uint height)
    {
        Assert.Equal(
            ListingPhotoSanitizeStatus.Malformed,
            ListingPhotoSanitizer.Sanitize(WithSize(kind, width, height), out _, out _));
    }

    [Fact]
    public void Jpeg_without_a_frame_header_before_its_scan_is_malformed()
    {
        byte[] jpeg = Fixture("exif-gps.jpg");
        int frame = FindJpegFrame(jpeg);
        int length = 2 + BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(frame + 2));
        byte[] withoutFrame = [.. jpeg[..frame], .. jpeg[(frame + length)..]];

        Assert.Equal(ListingPhotoSanitizeStatus.Malformed, ListingPhotoSanitizer.Sanitize(withoutFrame, out _, out _));
    }

    [Fact]
    public void Lossy_webp_without_its_start_code_is_malformed()
    {
        byte[] webp = WithSize("webp-lossy", 40, 24);
        webp[12 + 8 + 3] = 0;

        Assert.Equal(ListingPhotoSanitizeStatus.Malformed, ListingPhotoSanitizer.Sanitize(webp, out _, out _));
    }

    [Fact]
    public void Limits_are_fifty_megapixels_and_twelve_for_png()
    {
        Assert.Equal(50_000_000, ListingPhoto.MaximumPixelsFor(ListingPhotoFormat.Jpeg));
        Assert.Equal(50_000_000, ListingPhoto.MaximumPixelsFor(ListingPhotoFormat.Webp));
        Assert.Equal(12_000_000, ListingPhoto.MaximumPixelsFor(ListingPhotoFormat.Png));
    }

    /// <summary>A fixture whose headers declare the given size.</summary>
    internal static byte[] WithSize(string kind, uint width, uint height)
    {
        switch (kind)
        {
            case "jpeg":
                {
                    byte[] jpeg = Fixture("exif-gps.jpg");
                    int frame = FindJpegFrame(jpeg);
                    BinaryPrimitives.WriteUInt16BigEndian(jpeg.AsSpan(frame + 5), checked((ushort)height));
                    BinaryPrimitives.WriteUInt16BigEndian(jpeg.AsSpan(frame + 7), checked((ushort)width));
                    return jpeg;
                }
            case "png":
                {
                    byte[] png = Fixture("text-exif.png");
                    BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16), width);
                    BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20), height);
                    return png;
                }
            case "webp-extended":
                {
                    // VP8X canvas at 12 + 8 + 4: width and height minus one, 24 bits each.
                    byte[] webp = Fixture("exif-xmp.webp");
                    Assert.Equal("VP8X"u8.ToArray(), webp[12..16]);
                    WriteUInt24(webp.AsSpan(24), width - 1);
                    WriteUInt24(webp.AsSpan(27), height - 1);
                    return webp;
                }
            case "webp-lossy":
                {
                    // The fixture's VP8 frame alone, as a simple-format file.
                    byte[] extended = Fixture("exif-xmp.webp");
                    int vp8 = 12 + 8 + 10;
                    Assert.Equal("VP8 "u8.ToArray(), extended[vp8..(vp8 + 4)]);
                    int size = BinaryPrimitives.ReadInt32LittleEndian(extended.AsSpan(vp8 + 4));
                    byte[] frame = extended[vp8..(vp8 + 8 + size + (size & 1))];
                    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(8 + 6), checked((ushort)width));
                    BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(8 + 8), checked((ushort)height));
                    return Riff(frame);
                }
            case "webp-lossless":
                {
                    // A VP8L header: signature, then width and height minus one in 14 bits each.
                    byte[] frame = new byte[8 + 6];
                    "VP8L"u8.CopyTo(frame);
                    BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4), 6);
                    frame[8] = 0x2F;
                    BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(9), (width - 1) | ((height - 1) << 14));
                    return Riff(frame);
                }
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }
    }

    private static byte[] Riff(byte[] chunks)
    {
        byte[] file = new byte[12 + chunks.Length];
        "RIFF"u8.CopyTo(file);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(4), (uint)(chunks.Length + 4));
        "WEBP"u8.CopyTo(file.AsSpan(8));
        chunks.CopyTo(file, 12);
        return file;
    }

    private static void WriteUInt24(Span<byte> span, uint value)
    {
        span[0] = (byte)value;
        span[1] = (byte)(value >> 8);
        span[2] = (byte)(value >> 16);
    }

    /// <summary>Offset of the first start-of-frame marker (SOF0 or SOF2).</summary>
    private static int FindJpegFrame(byte[] jpeg)
    {
        int offset = 2;
        while (jpeg[offset + 1] is not (0xC0 or 0xC2))
            offset += 2 + BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(offset + 2));
        return offset;
    }

    private static byte[] Fixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
}
