using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ExcelDataReader;
using ExcelDataReader.Exceptions;

namespace HospitalMS.Business.Services;

internal sealed record TariffRow(
    string Code, string Description, string? Continues, string? Category, decimal? Amount, string? Note, Dictionary<string, decimal> PlanAmounts);

internal sealed record TariffFileContent(IReadOnlyList<TariffRow> Rows, IReadOnlyList<string> Plans, IReadOnlyList<string> Remarks);

/// <summary>
/// Reads the price lists that medical aids send out (.xlsx, .xls or .csv). Every list has its own layout, so the columns are
/// found by what is in them: codes, then descriptions, then amounts, one column of them for each plan. Hidden sheets are old
/// versions and are left out.
/// </summary>
internal static partial class TariffFile
{
    private const int MaxRows = 50_000;
    private const int MaxColumns = 60;

    [GeneratedRegex(@"^\d{4,6}$")]
    private static partial Regex CodePattern();

    [GeneratedRegex(@"amount|\bfees?\b|price|tariff|\bcost|\brate\b|^\$|^(zig|zwg|usd|zar)$", RegexOptions.IgnoreCase)]
    private static partial Regex AmountHeader();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    static TariffFile() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); // the reader asks for Windows-1252

    private readonly record struct Cell(string Text, decimal? Number)
    {
        public bool IsEmpty => Text.Length == 0;
    }

    public static TariffFileContent Read(byte[] content, string fileName)
    {
        var rows = new List<TariffRow>();
        var plans = new List<string>();
        var remarks = new List<string>();
        try
        {
            using var stream = new MemoryStream(content, writable: false);
            using var reader = Path.GetExtension(fileName).ToLowerInvariant() switch
            {
                ".csv" => ExcelReaderFactory.CreateCsvReader(stream, new ExcelReaderConfiguration { FallbackEncoding = Encoding.GetEncoding(1252) }),
                ".xlsx" or ".xls" => ExcelReaderFactory.CreateReader(stream),
                _ => throw new ArgumentException("Choose an Excel file (.xlsx or .xls) or a .csv file.")
            };
            var sheets = new List<(string Name, List<Cell[]> Cells)>();
            do
            {
                if (reader.VisibleState is null or "visible") sheets.Add((reader.Name?.Trim() ?? "", ReadCells(reader)));
            } while (reader.NextResult());

            foreach (var (name, cells) in sheets) ReadSheet(cells, sheets.Count > 1 ? name : null, rows, plans, remarks);
        }
        catch (Exception ex) when (ex is ExcelReaderException or InvalidDataException or IOException or System.Xml.XmlException or FormatException or NotSupportedException)
        {
            throw new ArgumentException("The file cannot be read. Save it again as .xlsx in Excel and try once more.");
        }
        if (rows.Count == 0)
            throw new ArgumentException("No tariff codes with amounts were found. The file needs a column of codes (4 to 6 digits), one of descriptions and at least one of amounts.");
        return new TariffFileContent(rows, plans, remarks);
    }

    private static List<Cell[]> ReadCells(IExcelDataReader reader)
    {
        var cells = new List<Cell[]>();
        while (reader.Read())
        {
            if (cells.Count == MaxRows) throw new ArgumentException($"The file has more than {MaxRows} rows.");
            var row = new Cell[Math.Min(reader.FieldCount, MaxColumns)];
            for (var i = 0; i < row.Length; i++)
                row[i] = reader.GetValue(i) switch
                {
                    null => new Cell("", null),
                    double d => FromNumber(d, reader.GetNumberFormatString(i)),
                    int n => FromNumber(n, reader.GetNumberFormatString(i)),
                    // Dates stand above the amounts and mean nothing here.
                    DateTime or TimeSpan => new Cell("", null),
                    var v => FromText(v.ToString()!)
                };
            cells.Add(row);
        }
        return cells;
    }

    private static Cell FromNumber(double value, string? format)
    {
        if (!double.IsFinite(value) || Math.Abs(value) > 1e12) return new Cell("", null);
        var number = (decimal)value;
        // 2003 shown as 02003 is the code 02003.
        var text = format is { Length: > 1 } && format.All(c => c == '0') && number == decimal.Truncate(number)
            ? number.ToString(format, CultureInfo.InvariantCulture) : number.ToString("0.############", CultureInfo.InvariantCulture);
        return new Cell(text, number);
    }

    private static Cell FromText(string value)
    {
        // Excel's sign for "this is text" sometimes ends up in the text.
        var text = Spaces().Replace(value, " ").Trim().TrimStart('\'');
        return new Cell(text, decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var n) ? n : null);
    }

    private static void ReadSheet(List<Cell[]> sheet, string? name, List<TariffRow> result, List<string> plans, List<string> remarks)
    {
        var width = sheet.Count == 0 ? 0 : sheet.Max(r => r.Length);
        Cell At(int row, int column) => column < sheet[row].Length ? sheet[row][column] : new Cell("", null);
        bool IsCode(int row, int column) => CodePattern().IsMatch(At(row, column).Text);

        // The first column that is mostly codes; amounts can look like codes, but stand further right.
        var codes = Enumerable.Range(0, width).Select(c => Enumerable.Range(0, sheet.Count).Count(r => IsCode(r, c))).ToArray();
        var most = codes.DefaultIfEmpty().Max();
        if (most == 0) return;
        var code = Array.FindIndex(codes, n => n * 2 >= most);
        var lines = Enumerable.Range(0, sheet.Count).Where(r => IsCode(r, code)).ToList();
        var first = lines[0];

        string Header(int column, Func<string, bool> fits) =>
            Enumerable.Range(0, first).Reverse().Select(r => At(r, column)).Where(c => c.Number is null).Select(c => c.Text).FirstOrDefault(t => t.Length > 0 && fits(t)) ?? "";
        int[] Columns(string word) => [.. Enumerable.Range(0, width).Where(c => c != code && Header(c, t => t.Length < 40 && t.Contains(word, StringComparison.OrdinalIgnoreCase)).Length > 0)];

        var description = Columns("descr").FirstOrDefault(code + 1);
        var category = Columns("categor");
        var grade = Columns("grade").FirstOrDefault(-1);
        // Amounts are often replaced by words such as "Cost + 40%", but not all of them.
        bool HasAmounts(int column)
        {
            int filled = lines.Count(r => !At(r, column).IsEmpty), numbers = lines.Count(r => At(r, column).Number is not null);
            return (filled * 2 >= lines.Count && numbers * 4 >= lines.Count) || (numbers > 0 && Header(column, _ => true) is var h && AmountHeader().IsMatch(h));
        }
        var amounts = Enumerable.Range(description + 1, Math.Max(0, width - description - 1))
            .Where(c => c != grade && !category.Contains(c) && HasAmounts(c)).ToList();
        // A single column of numbers could be anything, for example the schedule of a medicine.
        if (amounts.Count == 1 && Header(amounts[0], t => AmountHeader().IsMatch(t)).Length == 0) amounts.Clear();
        if (amounts.Count == 0)
        {
            remarks.Add($"{(name is null ? "The sheet" : $"Sheet \"{name}\"")} was left out: it has codes but no column of amounts.");
            return;
        }
        var names = amounts.Count == 1 ? [] : amounts.Select((c, i) =>
            Header(c, t => !AmountHeader().IsMatch(t)) is { Length: > 0 } h ? Cut(CultureInfo.InvariantCulture.TextInfo.ToTitleCase(h.ToLowerInvariant()), 50) : $"Plan {i + 1}").ToList();
        foreach (var plan in names)
            if (!plans.Contains(plan, StringComparer.OrdinalIgnoreCase)) plans.Add(plan);

        string? heading = null, main = null, mainPlace = null;
        var seen = new HashSet<(string, string, decimal?)>();
        for (var r = 0; r < sheet.Count; r++)
        {
            var text = At(r, description).Text;
            if (!IsCode(r, code))
            {
                if (text.Length == 0) text = At(r, code).Text; // some headings stand in the column of the codes
                if (text.Contains("descr", StringComparison.OrdinalIgnoreCase) && r <= first) continue; // the head of the table
                if (r > first && At(r, amounts[0]).Number is > 0 && remarks.Count < 20)
                    remarks.Add($"{(name is null ? "" : $"Sheet \"{name}\", ")}row {r + 1} has an amount but no code: {Cut(text, 60)}");
                else if (text.Length > 0 && At(r, amounts[0]).Number is null or 0)
                    (heading, main) = (Cut(text, 80), null);
                continue;
            }

            if (text.Length == 0) text = "(no description)";
            var group = category.Length > 0 ? string.Join(" · ", category.Select(c => At(r, c).Text).Where(t => t.Length > 0)) : heading;
            if (group != mainPlace) (main, mainPlace) = (null, group);
            var continues = main is not null && (char.IsLower(text[0]) || "-–\"".Contains(text[0]));
            if (!continues) main = text;
            if (grade >= 0 && !At(r, grade).IsEmpty) text += $", grade {At(r, grade).Text}";

            var paid = amounts.Select(c => At(r, c)).ToList();
            // Zero is how these lists say that there is no amount.
            var basis = paid[0].Number is > 0 and var n ? Math.Round(n, 4) : (decimal?)null;
            var others = new Dictionary<string, decimal>();
            for (var i = 0; i < names.Count; i++)
                if (paid[i].Number is > 0 and var other && Math.Round(other, 4) != basis) others.TryAdd(names[i], Math.Round(other, 4));
            var note = basis is null && paid[0].Number is null && !paid[0].IsEmpty ? Cut(paid[0].Text, 100) : null;

            var found = At(r, code).Text;
            if (!seen.Add((found, text, basis))) continue; // the same line once more
            var place = string.Join(" · ", new[] { name, group }.Where(t => !string.IsNullOrEmpty(t)));
            result.Add(new TariffRow(found, Cut(text, 500), continues ? Cut(main!, 500) : null, place.Length > 0 ? Cut(place, 200) : null, basis, note, others));
        }
    }

    private static string Cut(string text, int length) => text.Length <= length ? text : text[..(length - 1)] + "…";
}
