using System.Text;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.BulkImport;

/// <summary>Turns the bytes of an import file into text, in the encodings that Excel saves (ADR-0128).</summary>
public static class ImportFileText
{
    private const int ArabicWindowsCodePage = 1256;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static Result<string> Read(ReadOnlySpan<byte> file)
    {
        // Workbooks, not text: .xlsx is a zip archive, .xls has a header of its own.
        if (file.StartsWith("PK\u0003\u0004"u8) || file.StartsWith((ReadOnlySpan<byte>)[0xD0, 0xCF, 0x11, 0xE0]))
            return Result.Failure<string>(BulkImportErrors.NotCsv);

        string text = Decode(file);

        // No text holds this character, and the database refuses it.
        return text.Contains('\0', StringComparison.Ordinal)
            ? Result.Failure<string>(BulkImportErrors.NotCsv)
            : Result.Success(text);
    }

    private static string Decode(ReadOnlySpan<byte> file)
    {
        if (file.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
            file = file[3..];
        else if (file.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
            return Encoding.Unicode.GetString(file[2..]);
        else if (file.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
            return Encoding.BigEndianUnicode.GetString(file[2..]);

        try
        {
            return StrictUtf8.GetString(file);
        }
        catch (DecoderFallbackException)
        {
            // Excel's plain "CSV" on Arabic Windows. Arabic text in it is never valid UTF-8 in practice.
            return CodePagesEncodingProvider.Instance.GetEncoding(ArabicWindowsCodePage)!.GetString(file);
        }
    }
}
