using System.Text;
using Diyarak.Market.Application.BulkImport;
using Diyarak.Platform.BuildingBlocks;
using Xunit;

namespace Diyarak.Market.Application.Tests;

/// <summary>Import files as spreadsheets save them (ADR-0128).</summary>
public sealed class ImportFileTests
{
    private const string Header = "category,city,headline,publishingRole,transactionIntent,price,currency,isOnRequest,allowCalls";

    private static Result<IReadOnlyList<BulkImportRow>> Read(ReadOnlySpan<byte> file)
    {
        using var stream = new MemoryStream();
        stream.Write(file);
        return ImportFile.Read(stream);
    }

    // The same cases as in the portal's tests/typedNumber.test.ts.
    [Theory]
    [InlineData("50000", "50000")]
    [InlineData("٥٠٠٠٠", "50000")]
    [InlineData("۵۰۰۰۰", "50000")]
    [InlineData("50,000", "50000")]
    [InlineData("50.000", "50000")]
    [InlineData("50 000", "50000")]
    [InlineData("50\u00a0000", "50000")]
    [InlineData("٥٠٬٠٠٠", "50000")]
    [InlineData("٥٠،٠٠٠", "50000")]
    [InlineData("1,250,000", "1250000")]
    [InlineData("1,250.75", "1250.75")]
    [InlineData("1.250,75", "1250.75")]
    [InlineData("120,5", "120.5")]
    [InlineData("٨٥٫٥", "85.5")]
    [InlineData("٨٥٫٥٠٠", "85.500")]
    [InlineData("0.500", "0.500")]
    [InlineData(" \u200f007 ", "7")]
    public void Numbers_are_read_the_way_people_type_them(string typed, string number) =>
        Assert.Equal(decimal.Parse(number, System.Globalization.CultureInfo.InvariantCulture), TypedNumber.Read(typed));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("50 ألف")]
    [InlineData("1,2,3")]
    [InlineData("1,50,000")]
    [InlineData("1,250.000.5")]
    [InlineData("-5")]
    [InlineData("1e5")]
    [InlineData("99999999999999999999999999999999999")]
    public void What_is_not_a_number_is_not_guessed(string? typed) => Assert.Null(TypedNumber.Read(typed));

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    [InlineData("windows-1256")]
    public void Arabic_text_survives_every_encoding_of_Excel(string name)
    {
        Encoding encoding = name == "windows-1256" ? CodePagesEncodingProvider.Instance.GetEncoding(name)! : Encoding.GetEncoding(name);
        byte[] file = [.. encoding.GetPreamble(), .. encoding.GetBytes(Header + "\nPlot,طرطوس,أرض للبيع,Owner,Sell")];
        Assert.Equal("طرطوس", Assert.Single(Read(file).Value).City);
    }

    [Fact]
    public void Other_files_are_refused()
    {
        Assert.Equal(BulkImportErrors.UnreadableFile, Read([0x50, 0x4B, 3, 4, 20]).Error);
        Assert.Equal(BulkImportErrors.UnreadableFile, Read([0xD0, 0xCF, 0x11, 0xE0, 1]).Error);
        Assert.Equal(BulkImportErrors.UnreadableFile, Read("a\0b"u8).Error);
    }

    [Theory]
    [InlineData(",")]
    [InlineData(";")]
    [InlineData("\t")]
    public void Quoted_cells_keep_separators_quotes_and_line_breaks(string separator)
    {
        string csv = string.Join(separator, Header.Split(','))
            + "\r\n" + string.Join(separator, "Apartment", "\"طرطوس,; المركز\"", "\"شقة \"\"مطلة\"\"\nعلى البحر\"", "Owner", "Sell", "\"85,000\"", "USD");
        BulkImportRow row = Assert.Single(CsvParser.Parse(csv).Value);

        Assert.Equal("طرطوس,; المركز", row.City);
        Assert.Equal("شقة \"مطلة\"\nعلى البحر", row.Headline);
        Assert.Equal(85_000m, row.Price);
        Assert.Empty(row.Problems!);
    }

    [Fact]
    public void A_description_is_read_with_its_lines()
    {
        string csv = Header + ",الوصف\nPlot,حلب,أرض للبيع,Owner,Sell,5000,USD,,,\"على شارعين\nمع بئر\"\nPlot,حلب,أرض للبيع,Owner,Sell,5000,USD";
        Assert.Equal(["على شارعين\nمع بئر", null], CsvParser.Parse(csv).Value.Select(row => row.Description));
    }

    [Fact]
    public void A_negotiable_price_is_read_from_its_column()
    {
        IReadOnlyList<BulkImportRow> rows = CsvParser.Parse(
            Header + ",قابل للتفاوض\nPlot,حلب,أرض للبيع,Owner,Sell,5000,USD,,,نعم\nPlot,حلب,أرض للبيع,Owner,Sell,5000,USD\nPlot,حلب,أرض للبيع,Owner,Sell,5000,USD,,,قليلاً").Value;
        Assert.Equal([true, false, false], rows.Select(row => row.IsNegotiable));
        Assert.Equal(new BulkImportProblem(4, "isNegotiable", "قليلاً"), Assert.Single(rows[2].Problems!));
    }

    [Fact]
    public void Rows_keep_the_number_that_the_spreadsheet_shows()
    {
        // An empty row, a row whose last cells are missing, and a price that is no number.
        string csv = Header + "\r\n,,,,,,,,\r\nPlot,حلب,أرض للبيع,Owner,Sell,5000,USD\r\nPlot,حلب,أرض للبيع,Owner,Sell,كثير,USD,ربما,\r\n\r\n";
        IReadOnlyList<BulkImportRow> rows = CsvParser.Parse(csv).Value;

        Assert.Equal([3, 4], rows.Select(row => row.Number));
        Assert.Empty(rows[0].Problems!);
        Assert.Equal([new BulkImportProblem(4, "isOnRequest", "ربما"), new BulkImportProblem(4, "price", "كثير")], rows[1].Problems);
    }

    [Fact]
    public void A_separator_inside_an_unquoted_cell_is_reported()
    {
        BulkImportRow row = Assert.Single(CsvParser.Parse(Header + "\nPlot,حلب,أرض, قرب الطريق,Owner,Sell,5000,USD,,true").Value);
        Assert.Contains(new BulkImportProblem(2, "columns", null), row.Problems!);
    }

    [Theory]
    [InlineData(";;;\n;;;")]
    [InlineData("\"\"")]
    public void A_file_without_text_is_refused(string csv) =>
        Assert.Equal(BulkImportErrors.InvalidRequest, CsvParser.Parse(csv).Error);

    [Fact]
    public void A_quote_that_never_ends_is_refused_instead_of_swallowing_the_other_rows() =>
        Assert.Equal(BulkImportErrors.UnclosedQuote, CsvParser.Parse(Header + "\n\"Plot,حلب\nPlot,حلب").Error);
}
