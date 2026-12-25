using System.IO.Compression;
using System.Text;
using Diyarak.Market.Application.BulkImport;
using Xunit;

namespace Diyarak.Market.Application.Tests;

/// <summary>Excel workbooks as import files (ADR-0131).</summary>
public sealed class WorkbookReaderTests
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    private const string HeaderRow =
        """<row r="1"><c r="A1" t="inlineStr"><is><t>نوع العقار</t></is></c><c r="B1" t="inlineStr"><is><t>المدينة</t></is></c><c r="C1" t="inlineStr"><is><t>عنوان الإعلان</t></is></c><c r="D1" t="inlineStr"><is><t>صفة المعلن</t></is></c><c r="E1" t="inlineStr"><is><t>نوع العرض</t></is></c><c r="F1" t="inlineStr"><is><t>السعر</t></is></c><c r="G1" t="inlineStr"><is><t>اتصال</t></is></c></row>""";

    private static MemoryStream Workbook(string rows, string strings = "", string? sheets = null, string target = "worksheets/sheet1.xml")
    {
        var file = new MemoryStream();
        using (var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add("xl/workbook.xml", $"""<workbook xmlns="{Main}" xmlns:r="{Relations}"><sheets>{sheets ?? """<sheet name="1" sheetId="1" r:id="rId1"/>"""}</sheets></workbook>""");
            Add("xl/_rels/workbook.xml.rels", $"""<Relationships><Relationship Id="rId9" Target="worksheets/hidden.xml"/><Relationship Id="rId1" Target="{target}"/></Relationships>""");
            Add("xl/sharedStrings.xml", $"""<sst xmlns="{Main}">{strings}</sst>""");
            Add("xl/worksheets/hidden.xml", $"""<worksheet xmlns="{Main}"><sheetData/></worksheet>""");
            Add("xl/worksheets/sheet1.xml", $"""<worksheet xmlns="{Main}"><sheetData>{rows}</sheetData></worksheet>""");

            void Add(string name, string content)
            {
                using Stream part = archive.CreateEntry(name).Open();
                part.Write(Encoding.UTF8.GetBytes(content));
            }
        }

        file.Position = 0;
        return file;
    }

    private static string Cell(string cell, string strings = "")
    {
        using MemoryStream file = Workbook($"<row>{cell}</row>", strings);
        return WorkbookReader.Read(file, 10)!.SelectMany(row => row.Cells).SingleOrDefault() ?? "";
    }

    [Theory]
    [InlineData("""<c><v>50000</v></c>""", "50000")]
    [InlineData("""<c><v>8.5E4</v></c>""", "85000")]
    [InlineData("""<c><v>1250.125</v></c>""", "1250٫125")]
    [InlineData("""<c><v>0.30000000000000004</v></c>""", "0٫3")]
    [InlineData("""<c><f>1+1</f><v>2</v></c>""", "2")]
    [InlineData("""<c t="str"><f>A1</f><v>شقة</v></c>""", "شقة")]
    [InlineData("""<c t="b"><v>1</v></c>""", "1")]
    [InlineData("""<c t="s"><v>1</v></c>""", "حلب الجديدة")]
    [InlineData("""<c t="s"><v>7</v></c>""", "")]
    [InlineData("""<c t="s"><v>-1</v></c>""", "")]
    [InlineData("""<c s="4"/>""", "")]
    public void Cells_keep_what_the_spreadsheet_shows(string cell, string text) =>
        Assert.Equal(text, Cell(cell, "<si><t>دمشق</t></si><si><r><t>حلب </t></r><r><rPr><b/></rPr><t>الجديدة</t></r><rPh sb=\"0\" eb=\"1\"><t>x</t></rPh></si>"));

    [Fact]
    public void Decimals_are_not_taken_for_thousands()
    {
        Assert.Equal(1250.125m, TypedNumber.Read(Cell("<c><v>1250.125</v></c>")));
        Assert.Equal(85.5m, TypedNumber.Read(Cell("<c><v>85.5</v></c>")));
    }

    [Fact]
    public void Listings_keep_their_columns_and_row_numbers()
    {
        // Row 3 is empty, row 4 has no price, and a note stands past the last column.
        using MemoryStream file = Workbook(HeaderRow + """
            <row r="3"><c r="A3" s="1"/></row>
            <row r="4"><c r="A4" t="inlineStr"><is><t>شقة</t></is></c><c r="B4" t="inlineStr"><is><t>حلب</t></is></c><c r="C4" t="inlineStr"><is><t>شقة للبيع</t></is></c><c r="D4" t="inlineStr"><is><t>مكتب عقاري</t></is></c><c r="E4" t="inlineStr"><is><t>للبيع</t></is></c><c r="G4" t="b"><v>1</v></c><c r="AB4" t="inlineStr"><is><t>ملاحظة</t></is></c></row>
            """);
        BulkImportRow row = Assert.Single(ImportFile.Read(file).Value);

        Assert.Equal(4, row.Number);
        Assert.Equal("شقة للبيع", row.Headline);
        Assert.Null(row.Price);
        Assert.True(row.AllowCalls);
        Assert.Empty(row.Problems!);
    }

    [Fact]
    public void The_first_visible_sheet_is_read()
    {
        const string Sheets = """<sheet name="0" sheetId="2" state="hidden" r:id="rId9"/><sheet name="1" sheetId="1" r:id="rId1"/>""";
        using MemoryStream file = Workbook("<row><c><v>5</v></c></row>", sheets: Sheets, target: "/xl/worksheets/sheet1.xml");
        Assert.Equal("5", Assert.Single(Assert.Single(WorkbookReader.Read(file, 10)!).Cells));
    }

    [Fact]
    public void Too_many_listings_are_noticed_without_reading_all()
    {
        string rows = string.Concat(Enumerable.Repeat("""<row><c t="inlineStr"><is><t>شقة</t></is></c></row>""", 5_000));
        using MemoryStream file = Workbook(HeaderRow + rows);
        Assert.Equal(BulkImportListingsUseCase.MaximumRows + 1, ImportFile.Read(file).Value.Count);
    }

    [Fact]
    public void Broken_workbooks_and_other_archives_are_refused()
    {
        using MemoryStream broken = Workbook("<row><c>");
        Assert.Equal(BulkImportErrors.UnreadableFile, ImportFile.Read(broken).Error);

        using MemoryStream entity = Workbook("<row><c><v>&x;</v></c></row>");
        Assert.Equal(BulkImportErrors.UnreadableFile, ImportFile.Read(entity).Error);

        using MemoryStream missing = Workbook("", target: "worksheets/none.xml");
        Assert.Equal(BulkImportErrors.UnreadableFile, ImportFile.Read(missing).Error);

        using var archive = new MemoryStream();
        using (var zip = new ZipArchive(archive, ZipArchiveMode.Create, leaveOpen: true))
            zip.CreateEntry("word/document.xml");
        Assert.Equal(BulkImportErrors.UnreadableFile, ImportFile.Read(archive).Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_small_archive_that_unpacks_to_very_much_is_refused(bool understated)
    {
        const int Spaces = 40 * 1024 * 1024;
        using MemoryStream file = Workbook(new string(' ', Spaces) + "<row><c><v>5</v></c></row>");
        Assert.InRange(file.Length, 1, 2 * 1024 * 1024);

        if (understated)
        {
            // The size as the archive's directory states it, replaced by a small one.
            Span<byte> bytes = file.GetBuffer().AsSpan(0, (int)file.Length);
            int entry = bytes.LastIndexOf("PK\u0001\u0002"u8);
            BitConverter.TryWriteBytes(bytes[(entry + 24)..], 1_000);
        }

        Assert.Null(WorkbookReader.Read(file, 10));
    }
}
