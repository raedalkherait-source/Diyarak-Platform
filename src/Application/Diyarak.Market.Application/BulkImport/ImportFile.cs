using System.Text;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.BulkImport;

/// <summary>Reads the listings in an import file: an Excel workbook, or text in the encodings that Excel saves (ADR-0128, ADR-0131).</summary>
public static class ImportFile
{
    private const int ArabicWindowsCodePage = 1256;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static Result<IReadOnlyList<BulkImportRow>> Read(MemoryStream file)
    {
        ArgumentNullException.ThrowIfNull(file);
        ReadOnlySpan<byte> bytes = file.GetBuffer().AsSpan(0, (int)file.Length);

        if (bytes.StartsWith("PK\u0003\u0004"u8))
        {
            // The names of the columns, and one row more than allowed, to notice that there are too many.
            file.Position = 0;
            return WorkbookReader.Read(file, BulkImportListingsUseCase.MaximumRows + 2) is { } rows
                ? CsvParser.ReadRows(rows, separated: false)
                : Result.Failure<IReadOnlyList<BulkImportRow>>(BulkImportErrors.UnreadableFile);
        }

        // Excel's old .xls files, and workbooks with a password.
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xD0, 0xCF, 0x11, 0xE0]))
            return Result.Failure<IReadOnlyList<BulkImportRow>>(BulkImportErrors.UnreadableFile);

        string text = Decode(bytes);

        // No text holds this character, and the database refuses it.
        return text.Contains('\0', StringComparison.Ordinal)
            ? Result.Failure<IReadOnlyList<BulkImportRow>>(BulkImportErrors.UnreadableFile)
            : CsvParser.Parse(text);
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
