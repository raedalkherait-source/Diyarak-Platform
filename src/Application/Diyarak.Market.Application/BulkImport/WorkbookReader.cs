using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace Diyarak.Market.Application.BulkImport;

/// <summary>A row that has text: its number in the spreadsheet, and its cells from the first column on.</summary>
public sealed record ImportCells(int Number, IReadOnlyList<string> Cells);

/// <summary>
/// Reads the cells of an Excel workbook (.xlsx), which is a zip archive of XML files (ADR-0131).
/// Only what an import needs: the values on the first visible sheet, without formats or formulas.
/// </summary>
public static class WorkbookReader
{
    // An upload has at most 2 MB, but a small archive can unpack to very much.
    private const long MaximumPartBytes = 30 * 1024 * 1024;
    private const int MaximumColumns = 100;

    /// <summary>The first rows with text, at most <paramref name="maximumRows"/>; null when the file is no workbook.</summary>
    public static IReadOnlyList<ImportCells>? Read(Stream file, int maximumRows)
    {
        ArgumentNullException.ThrowIfNull(file);

        try
        {
            using var archive = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
            if (FindSheet(archive) is not { } sheet)
                return null;

            return ReadRows(sheet, ReadSharedStrings(archive), maximumRows);
        }
        catch (Exception exception) when (exception is InvalidDataException or XmlException or IOException or NotSupportedException)
        {
            return null;
        }
    }

    private static ZipArchiveEntry? FindSheet(ZipArchive archive)
    {
        string? relation = null;
        using (XmlReader? workbook = Open(archive.GetEntry("xl/workbook.xml")))
        {
            while (relation is null && workbook?.Read() == true)
            {
                if (IsStart(workbook, "sheet") && workbook.GetAttribute("state") is null or "visible")
                    relation = AttributeByLocalName(workbook, "id");
            }
        }

        using XmlReader? relations = Open(archive.GetEntry("xl/_rels/workbook.xml.rels"));
        while (relation is not null && relations?.Read() == true)
        {
            if (IsStart(relations, "Relationship") && relations.GetAttribute("Id") == relation && relations.GetAttribute("Target") is { } target)
                return archive.GetEntry(target.StartsWith('/') ? target[1..] : $"xl/{target}");
        }

        return null;
    }

    /// <summary>Texts are kept once, in a part of their own, and cells refer to them by position.</summary>
    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        List<string> strings = [];
        using XmlReader? reader = Open(archive.GetEntry("xl/sharedStrings.xml"));

        while (reader?.Read() == true)
        {
            if (IsStart(reader, "si"))
                strings.Add(ReadText(reader));
        }

        return strings;
    }

    private static List<ImportCells> ReadRows(ZipArchiveEntry sheet, List<string> strings, int maximumRows)
    {
        List<ImportCells> rows = [];
        List<string> cells = [];
        int number = 0;
        int column = 0;
        using XmlReader reader = Open(sheet)!;

        while (rows.Count < maximumRows && reader.Read())
        {
            if (IsStart(reader, "row"))
            {
                // Rows and cells without a position follow the one before.
                number = int.TryParse(reader.GetAttribute("r"), NumberStyles.None, CultureInfo.InvariantCulture, out int row) ? row : number + 1;
                cells = [];
                column = 0;
            }
            else if (IsStart(reader, "c"))
            {
                column = ColumnOf(reader.GetAttribute("r")) ?? column + 1;
                string text = ReadCell(reader, strings);
                if (text.Length == 0 || column > MaximumColumns)
                    continue;

                while (cells.Count < column)
                    cells.Add("");
                cells[column - 1] = text;
            }
            else if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "row" && cells.Count > 0)
            {
                rows.Add(new ImportCells(number, cells));
            }
        }

        return rows;
    }

    private static string ReadCell(XmlReader reader, List<string> strings)
    {
        string type = reader.GetAttribute("t") ?? "n";
        if (type == "inlineStr")
            return ReadText(reader).Trim();

        string value = ReadText(reader, "v").Trim();
        return type switch
        {
            "s" => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int index) && index < strings.Count
                ? strings[index].Trim()
                : "",
            // Excel stores 85000 also as 8.5E4. The Arabic decimal separator cannot be taken for one of
            // thousands, which a dot before three digits would be (ADR-0127).
            "n" when double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && Math.Abs(number) < 1e15 =>
                ((decimal)number).ToString("0.##########", CultureInfo.InvariantCulture).Replace('.', '٫'),
            _ => value,
        };
    }

    /// <summary>The text of the named elements inside the current one, without pronunciation hints.</summary>
    private static string ReadText(XmlReader reader, string element = "t")
    {
        if (reader.IsEmptyElement)
            return "";

        var text = new StringBuilder();
        int depth = reader.Depth;
        bool inside = false;
        int hint = -1;

        while (reader.Read() && reader.Depth > depth)
        {
            if (reader.NodeType == XmlNodeType.Element && !reader.IsEmptyElement)
            {
                if (reader.LocalName == "rPh" && hint < 0)
                    hint = reader.Depth;
                inside = hint < 0 && reader.LocalName == element;
            }
            else if (reader.NodeType == XmlNodeType.EndElement)
            {
                if (reader.Depth == hint)
                    hint = -1;
                inside = false;
            }
            else if (inside && reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace)
            {
                text.Append(reader.Value);
            }
        }

        return text.ToString();
    }

    /// <summary>The column of a position such as AB12, counted from 1.</summary>
    private static int? ColumnOf(string? position)
    {
        int column = 0;
        foreach (char letter in (position ?? "").TakeWhile(char.IsAsciiLetterUpper).Take(3))
            column = column * 26 + (letter - 'A' + 1);
        return column > 0 ? column : null;
    }

    private static bool IsStart(XmlReader reader, string name) =>
        reader.NodeType == XmlNodeType.Element && reader.LocalName == name;

    /// <summary>The prefix and the namespace of this attribute differ between Excel's two file variants.</summary>
    private static string? AttributeByLocalName(XmlReader reader, string name)
    {
        string? value = null;
        while (reader.MoveToNextAttribute())
        {
            if (reader.LocalName == name && reader.Prefix.Length > 0)
                value = reader.Value;
        }

        reader.MoveToElement();
        return value;
    }

    private static XmlReader? Open(ZipArchiveEntry? part)
    {
        if (part is null)
            return null;

        // The size that the archive states; the stream ends there even when the part holds more.
        if (part.Length > MaximumPartBytes)
            throw new InvalidDataException("A part of the workbook is too large.");

        return XmlReader.Create(
            part.Open(),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true });
    }
}
