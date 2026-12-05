using System.Buffers.Binary;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ExpandedListingPhotoSanitizerTests
{
    [Fact]
    public void ReadExifOrientation_returns_null_for_too_short_tiff()
    {
        Assert.Null(ListingPhotoSanitizer.ReadExifOrientation([0x4D, 0x4D, 0x00, 0x2A, 0x00]));
    }

    [Fact]
    public void ReadExifOrientation_returns_null_for_invalid_byte_order()
    {
        byte[] tiff = [0x00, 0x00, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08];
        Assert.Null(ListingPhotoSanitizer.ReadExifOrientation(tiff));
    }

    [Fact]
    public void ReadExifOrientation_returns_null_for_wrong_magic()
    {
        byte[] tiff = [0x4D, 0x4D, 0x00, 0x99, 0x00, 0x00, 0x00, 0x08];
        Assert.Null(ListingPhotoSanitizer.ReadExifOrientation(tiff));
    }

    [Fact]
    public void ReadExifOrientation_reads_big_endian_orientation()
    {
        byte[] tiff = BuildTiff(bigEndian: true, orientation: 6);
        Assert.Equal((ushort)6, ListingPhotoSanitizer.ReadExifOrientation(tiff));
    }

    [Fact]
    public void ReadExifOrientation_reads_little_endian_orientation()
    {
        byte[] tiff = BuildTiff(bigEndian: false, orientation: 3);
        Assert.Equal((ushort)3, ListingPhotoSanitizer.ReadExifOrientation(tiff));
    }

    [Fact]
    public void ReadExifOrientation_returns_null_for_orientation_out_of_range()
    {
        byte[] tiff = BuildTiff(bigEndian: true, orientation: 9);
        Assert.Null(ListingPhotoSanitizer.ReadExifOrientation(tiff));
    }

    [Fact]
    public void ReadExifOrientation_returns_value_1_for_upright()
    {
        byte[] tiff = BuildTiff(bigEndian: true, orientation: 1);
        Assert.Equal((ushort)1, ListingPhotoSanitizer.ReadExifOrientation(tiff));
    }

    [Fact]
    public void ReadExifOrientation_returns_value_8_for_max_valid()
    {
        byte[] tiff = BuildTiff(bigEndian: true, orientation: 8);
        Assert.Equal((ushort)8, ListingPhotoSanitizer.ReadExifOrientation(tiff));
    }

    [Fact]
    public void ReadExifOrientation_returns_null_for_ifd_offset_past_end()
    {
        byte[] tiff = [0x4D, 0x4D, 0x00, 0x2A, 0x00, 0x00, 0x00, 0xFF];
        Assert.Null(ListingPhotoSanitizer.ReadExifOrientation(tiff));
    }

    [Fact]
    public void Sanitize_returns_unsupported_for_empty_input()
    {
        var status = ListingPhotoSanitizer.Sanitize([], out var format, out var output);
        Assert.Equal(ListingPhotoSanitizeStatus.UnsupportedFormat, status);
        Assert.Empty(output);
    }

    [Fact]
    public void Sanitize_returns_unsupported_for_bmp()
    {
        byte[] bmp = [0x42, 0x4D, 0x00, 0x00, 0x00, 0x00];
        var status = ListingPhotoSanitizer.Sanitize(bmp, out _, out _);
        Assert.Equal(ListingPhotoSanitizeStatus.UnsupportedFormat, status);
    }

    [Fact]
    public void Sanitize_returns_malformed_for_truncated_jpeg_header()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00];
        var status = ListingPhotoSanitizer.Sanitize(jpeg, out var format, out _);
        Assert.Equal(ListingPhotoSanitizeStatus.Malformed, status);
        Assert.Equal(ListingPhotoFormat.Jpeg, format);
    }

    [Fact]
    public void Sanitize_returns_malformed_for_png_missing_ihdr()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x00, (byte)'I', (byte)'E', (byte)'N', (byte)'D',
            0x00, 0x00, 0x00, 0x00];
        var status = ListingPhotoSanitizer.Sanitize(png, out var format, out _);
        Assert.Equal(ListingPhotoSanitizeStatus.Malformed, status);
        Assert.Equal(ListingPhotoFormat.Png, format);
    }

    [Fact]
    public void Sanitize_returns_malformed_for_webp_with_bad_riff_size()
    {
        byte[] webp = new byte[20];
        "RIFF"u8.CopyTo(webp);
        BinaryPrimitives.WriteUInt32LittleEndian(webp.AsSpan(4), 0xFFFFFFFF);
        "WEBP"u8.CopyTo(webp.AsSpan(8));
        var status = ListingPhotoSanitizer.Sanitize(webp, out var format, out _);
        Assert.Equal(ListingPhotoSanitizeStatus.Malformed, status);
        Assert.Equal(ListingPhotoFormat.Webp, format);
    }

    [Fact]
    public void Sanitize_idempotent_on_already_sanitized_jpeg()
    {
        byte[] original = ReadFixture("exif-gps.jpg");
        ListingPhotoSanitizer.Sanitize(original, out _, out byte[] first);
        ListingPhotoSanitizer.Sanitize(first, out _, out byte[] second);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Sanitize_idempotent_on_already_sanitized_png()
    {
        byte[] original = ReadFixture("text-exif.png");
        ListingPhotoSanitizer.Sanitize(original, out _, out byte[] first);
        ListingPhotoSanitizer.Sanitize(first, out _, out byte[] second);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Sanitize_idempotent_on_already_sanitized_webp()
    {
        byte[] original = ReadFixture("exif-xmp.webp");
        ListingPhotoSanitizer.Sanitize(original, out _, out byte[] first);
        ListingPhotoSanitizer.Sanitize(first, out _, out byte[] second);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Status_enum_values_are_distinct()
    {
        var values = Enum.GetValues<ListingPhotoSanitizeStatus>();
        Assert.Equal(values.Length, values.Distinct().Count());
        Assert.Equal(3, values.Length);
    }

    private static byte[] BuildTiff(bool bigEndian, ushort orientation)
    {
        byte[] tiff = new byte[26];
        if (bigEndian)
        {
            tiff[0] = (byte)'M'; tiff[1] = (byte)'M';
            BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(2), 42);
            BinaryPrimitives.WriteUInt32BigEndian(tiff.AsSpan(4), 8);
            BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(8), 1);
            BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(10), 0x0112);
            BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(12), 3);
            BinaryPrimitives.WriteUInt32BigEndian(tiff.AsSpan(14), 1);
            BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(18), orientation);
        }
        else
        {
            tiff[0] = (byte)'I'; tiff[1] = (byte)'I';
            BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(2), 42);
            BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(4), 8);
            BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(8), 1);
            BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(10), 0x0112);
            BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(12), 3);
            BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(14), 1);
            BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(18), orientation);
        }
        return tiff;
    }

    private static byte[] ReadFixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
}
