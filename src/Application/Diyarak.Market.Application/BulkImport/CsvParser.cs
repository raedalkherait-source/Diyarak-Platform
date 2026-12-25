using System.Text;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.BulkImport;

/// <summary>Reads import files as spreadsheets save them: quoted cells, and commas, semicolons or tabs between them.</summary>
public static class CsvParser
{
    private static readonly string[] RequiredColumns = ["category", "city", "headline", "publishingRole", "transactionIntent"];

    public static Result<IReadOnlyList<BulkImportRow>> Parse(string csvContent)
    {
        if (string.IsNullOrWhiteSpace(csvContent))
            return Result.Failure<IReadOnlyList<BulkImportRow>>(BulkImportErrors.InvalidRequest);

        List<List<string>>? lines = ReadCells(csvContent);
        if (lines is null)
            return Result.Failure<IReadOnlyList<BulkImportRow>>(BulkImportErrors.UnclosedQuote);

        int header = lines.FindIndex(HasContent);
        if (header < 0)
            return Result.Failure<IReadOnlyList<BulkImportRow>>(BulkImportErrors.InvalidRequest);

        var columns = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < lines[header].Count; i++)
        {
            if (ImportWords.Column(lines[header][i]) is { } column)
                columns.TryAdd(column, i);
        }

        if (!Array.TrueForAll(RequiredColumns, columns.ContainsKey))
            return Result.Failure<IReadOnlyList<BulkImportRow>>(BulkImportErrors.MissingColumns);

        List<BulkImportRow> rows = [];
        for (int i = header + 1; i < lines.Count; i++)
        {
            if (HasContent(lines[i]))
                rows.Add(ReadRow(lines[i], columns, lines[header].Count, number: i + 1));
        }

        return rows.Count > 0
            ? Result.Success<IReadOnlyList<BulkImportRow>>(rows)
            : Result.Failure<IReadOnlyList<BulkImportRow>>(BulkImportErrors.InvalidRequest);
    }

    private static BulkImportRow ReadRow(List<string> cells, Dictionary<string, int> columns, int width, int number)
    {
        List<BulkImportProblem> problems = [];

        // Cells past the last column mean that a separator inside a cell moved the others.
        if (cells.Skip(width).Any(cell => cell.Length > 0))
            problems.Add(new BulkImportProblem(number, "columns", null));

        string? Get(string name) =>
            columns.TryGetValue(name, out int index) && index < cells.Count && cells[index].Length > 0 ? cells[index] : null;

        bool GetAnswer(string name)
        {
            string? text = Get(name);
            bool? answer = ImportWords.Answer(text);
            if (text is not null && answer is null)
                problems.Add(new BulkImportProblem(number, name, text));
            return answer ?? false;
        }

        string? priceText = Get("price");
        decimal? price = TypedNumber.Read(priceText);
        bool isOnRequest = GetAnswer("isOnRequest");
        if (priceText is not null && price is null && !isOnRequest)
            problems.Add(new BulkImportProblem(number, "price", priceText));

        return new BulkImportRow(
            Get("category") ?? "",
            Get("city") ?? "",
            Get("governorate"),
            Get("district"),
            Get("headline") ?? "",
            Get("publishingRole") ?? "",
            Get("transactionIntent") ?? "",
            price,
            Get("currency"),
            isOnRequest,
            GetAnswer("allowCalls"),
            GetAnswer("allowWhatsApp"),
            number,
            problems);
    }

    private static bool HasContent(List<string> cells) => cells.Exists(cell => cell.Length > 0);

    /// <summary>The rows with their cells, empty rows included; null when a quoted cell never ends.</summary>
    private static List<List<string>>? ReadCells(string text)
    {
        char separator = FindSeparator(text);
        List<List<string>> rows = [];
        List<string> row = [];
        var cell = new StringBuilder();
        bool quoted = false;

        for (int i = 0; i < text.Length; i++)
        {
            char character = text[i];

            if (quoted)
            {
                if (character != '"')
                    cell.Append(character);
                else if (i + 1 < text.Length && text[i + 1] == '"')
                    cell.Append(text[++i]);
                else
                    quoted = false;
            }
            else if (character == '"' && IsBlank(cell))
            {
                cell.Clear();
                quoted = true;
            }
            else if (character == separator)
            {
                EndCell();
            }
            else if (character is '\n' or '\r')
            {
                if (character == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    i++;
                EndCell();
                rows.Add(row);
                row = [];
            }
            else
            {
                cell.Append(character);
            }
        }

        if (quoted)
            return null;

        EndCell();
        rows.Add(row);
        return rows;

        void EndCell()
        {
            row.Add(cell.ToString().Trim());
            cell.Clear();
        }
    }

    private static bool IsBlank(StringBuilder cell)
    {
        for (int i = 0; i < cell.Length; i++)
        {
            if (!char.IsWhiteSpace(cell[i]))
                return false;
        }

        return true;
    }

    /// <summary>The separator that the first line with text uses most. Excel takes it from the computer's region.</summary>
    private static char FindSeparator(string text)
    {
        ReadOnlySpan<char> line = text.AsSpan().TrimStart("\r\n ");
        int end = line.IndexOfAny('\r', '\n');
        if (end >= 0)
            line = line[..end];

        char separator = ',';
        foreach (char candidate in ";\t")
        {
            if (line.Count(candidate) > line.Count(separator))
                separator = candidate;
        }

        return separator;
    }
}
