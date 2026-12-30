using HospitalMS.Business.Models;
using HospitalMS.Common.Time;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Shapes;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;

namespace HospitalMS.Web.Documents;

/// <summary>What every document needs besides its data.</summary>
/// <param name="Issuer">Who it is from: the hospital now, or as it was when an invoice was issued.</param>
/// <param name="Logo">PNG or JPEG.</param>
public sealed record DocumentContext(HospitalClock Clock, HospitalIdentity Issuer, byte[]? Logo, string? PreparedBy)
{
    public string Day(DateOnly day) => day.ToString(Clock.DateFormat);
    public string Date(DateTime utc) => Clock.ToLocal(utc).ToString(Clock.DateFormat);
    public string LongDate(DateTime utc) => Clock.ToLocal(utc).ToString(Clock.LongDateFormat);
    public string DateAndTime(DateTime utc) => Clock.ToLocal(utc).ToString(Clock.DateTimeFormat);
    public string Money(decimal amount) => Issuer.Money(amount);
}

public enum Tone { Plain, Good, Bad }

/// <param name="Weight">Its share of the width of the table.</param>
/// <param name="Right">For numbers.</param>
internal sealed record Column(string Title, double Weight, bool Right = false);

/// <param name="Sub">A second, smaller line.</param>
internal sealed record Cell(string Text, string? Sub = null, bool Bold = false, Tone Tone = Tone.Plain)
{
    public static implicit operator Cell(string text) => new(text);
}

/// <summary>One line of a table.</summary>
internal sealed class Row(params Cell[] cells)
{
    public Cell[] Cells { get; } = cells;

    /// <summary>A heading with its own totals; the lines after it are its parts.</summary>
    public bool IsGroup { get; init; }
}

internal sealed record KeyFigure(string Label, string Value, string? Note = null, Tone Tone = Tone.Plain);

/// <param name="Value">What the length of the bar shows.</param>
/// <param name="Text">The value as it is written beside it.</param>
internal sealed record Bar(string Label, decimal Value, string Text);

/// <summary>
/// The design of the hospital's PDF documents: letterhead, running head, page numbers and the parts they are made of. What a
/// document says is in <see cref="FinanceDocuments"/>, <see cref="AnalyticsDocuments"/>, <see cref="BillingDocuments"/> and
/// <see cref="ClinicalDocuments"/>.
/// </summary>
internal sealed class Report
{
    // The colours of the site; see site.css.
    private static readonly Color Navy = new(0x07, 0x38, 0x5c), Blue = new(0x1a, 0x77, 0xa6), Gold = new(0xf5, 0xc6, 0x19),
        Ink = new(0x1f, 0x33, 0x44), Muted = new(0x56, 0x6a, 0x7c), Line = new(0xdc, 0xe6, 0xef), Tint = new(0xf0, 0xf5, 0xfa),
        Good = new(0x17, 0x69, 0x4a), Bad = new(0xb3, 0x30, 0x2a), BadTint = new(0xfd, 0xec, 0xeb);

    private const double Margin = 1.8, BarThickness = 0.32, ChartHeight = 3.4;
    private const int LongestWord = 24;

    private readonly DocumentContext _context;
    private readonly Document _document = new();
    private readonly Section _page;
    private readonly double _width;

    /// <param name="reference">Beside the title: a number, a period or a patient. It is repeated on each page.</param>
    public Report(DocumentContext context, string title, string reference, string? detail = null, bool landscape = false)
    {
        DocumentFonts.Install();
        _context = context;
        _document.Info.Title = $"{title} – {reference}";
        _document.Info.Author = context.Issuer.Name;

        var normal = _document.Styles[StyleNames.Normal]!;
        (normal.Font.Name, normal.Font.Size, normal.Font.Color) = (DocumentFonts.Main, 9, Ink);

        _page = _document.AddSection();
        var setup = _page.PageSetup;
        var (across, down) = landscape ? (29.7, 21.0) : (21.0, 29.7);
        (setup.PageWidth, setup.PageHeight) = (Cm(across), Cm(down));
        (setup.LeftMargin, setup.RightMargin, setup.TopMargin, setup.BottomMargin) = (Cm(Margin), Cm(Margin), Cm(2.3), Cm(2.1));
        (setup.HeaderDistance, setup.FooterDistance) = (Cm(1.1), Cm(0.9));
        setup.DifferentFirstPageHeaderFooter = true;
        _width = across - 2 * Margin;

        AddLetterhead(title, reference, detail);
        AddRunningHead(title, reference);
        AddFooter(_page.Footers.FirstPage);
        AddFooter(_page.Footers.Primary);
    }

    // ── Parts ────────────────────────────────────────────────────────────────

    /// <summary>What a reader has to know first, for example that an invoice was voided.</summary>
    public Report Warning(string text)
    {
        var table = NewTable(_width);
        var cell = table.AddRow()[0];
        cell.Shading.Color = BadTint;
        cell.Borders.Left = new Border { Width = 3, Color = Bad };
        Pad(table, 5);
        Write(cell.AddParagraph(), text, bold: true, color: Bad);
        return Space(8);
    }

    /// <summary>The numbers a report is opened for, in one row.</summary>
    public Report KeyFigures(params KeyFigure[] figures)
    {
        const double gap = 0.3;
        var each = (_width - gap * (figures.Length - 1)) / figures.Length;
        var table = NewTable([.. figures.SelectMany((_, i) => i == 0 ? new[] { each } : [gap, each])]);
        var row = table.AddRow();
        for (var i = 0; i < figures.Length; i++)
        {
            var (figure, cell) = (figures[i], row[2 * i]);
            cell.Shading.Color = Tint;
            cell.Borders.Top = new Border { Width = 2, Color = Navy };
            Write(Paragraph(cell, before: 5), figure.Label, 7.5, color: Muted);
            // Large, unless a long amount would not fit in its tile.
            var size = Math.Min(15, each * 46 / Math.Max(1, figure.Value.Length));
            Write(Paragraph(cell, after: figure.Note is null ? 6 : 0), figure.Value.Replace(' ', '\u00a0'), size, true, Of(figure.Tone, Navy));
            if (figure.Note is not null) Write(Paragraph(cell, after: 6), figure.Note, 7.5, color: Muted);
        }
        return Space(6);
    }

    public Report Heading(string text)
    {
        var heading = _page.AddParagraph();
        (heading.Format.SpaceBefore, heading.Format.SpaceAfter, heading.Format.KeepWithNext) = (12, 4, true);
        Write(heading, text, 11.5, true, Navy);
        return this;
    }

    /// <summary>How the numbers are counted, or what else a reader should know.</summary>
    public Report Note(string text)
    {
        var note = _page.AddParagraph();
        (note.Format.SpaceBefore, note.Format.SpaceAfter) = (2, 4);
        Write(note, text, 8, color: Muted);
        return this;
    }

    public Report Text(string text, bool bold = false)
    {
        var paragraph = _page.AddParagraph();
        (paragraph.Format.SpaceBefore, paragraph.Format.SpaceAfter) = (2, 4);
        Write(paragraph, text, bold: bold);
        return this;
    }

    /// <summary>A heading and what somebody wrote, over several pages if needed. Nothing when it is empty.</summary>
    public Report Prose(string title, string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return this;
        Heading(title);
        // One paragraph for each line, so that long texts break between pages and never in the middle of a table.
        foreach (var line in text.Trim().ReplaceLineEndings("\n").Split('\n'))
        {
            var paragraph = _page.AddParagraph();
            (paragraph.Format.Font.Size, paragraph.Format.LineSpacingRule, paragraph.Format.LineSpacing) = (10, LineSpacingRule.Multiple, 1.15);
            Write(paragraph, line, 10);
        }
        return this;
    }

    /// <summary>Names and values, in two columns when the page is shared. Those without a value are left out.</summary>
    public Report Facts(params (string Label, string? Value)[] facts)
    {
        var shown = facts.Where(f => !string.IsNullOrWhiteSpace(f.Value)).ToArray();
        if (shown.Length == 0) return this;
        var table = NewTable(_width * .16, _width * .34, _width * .16, _width * .34);
        Pad(table, 2.5);
        for (var i = 0; i < shown.Length; i += 2)
        {
            var row = table.AddRow();
            row.Borders.Bottom = new Border { Width = .5, Color = Line };
            for (var n = 0; n < 2 && i + n < shown.Length; n++)
            {
                Write(row[2 * n].AddParagraph(), shown[i + n].Label, 8, color: Muted);
                Write(row[2 * n + 1].AddParagraph(), shown[i + n].Value!, bold: true);
            }
        }
        return Space(4);
    }

    /// <summary>Amounts under each other at the right edge, as at the end of an invoice. The one in bold is the result.</summary>
    public Report Amounts(params (string Label, string Value, bool Bold)[] amounts)
    {
        var table = NewTable(_width - 9, 5, 4);
        table.Rows.LeftIndent = 0;
        Pad(table, 3);
        foreach (var (label, value, bold) in amounts)
        {
            var row = table.AddRow();
            row.KeepWith = table.Rows.Count < amounts.Length ? 1 : 0;
            for (var i = 1; i < 3; i++)
            {
                row[i].Borders.Bottom = new Border { Width = .5, Color = Line };
                if (bold) row[i].Shading.Color = Tint;
            }
            Write(row[1].AddParagraph(), label, bold ? 10 : 9, bold, bold ? Navy : Muted);
            Write(Paragraph(row[2], right: true), value, bold ? 10 : 9, bold, bold ? Navy : Ink);
        }
        return Space(4);
    }

    /// <summary>A table whose head is repeated on each page.</summary>
    public Report Table(IReadOnlyList<Column> columns, IEnumerable<Row> rows, Row? total = null, string empty = "Nothing was recorded.")
    {
        var lines = rows.ToList();
        if (lines.Count == 0) return Text(empty);

        var weight = columns.Sum(c => c.Weight);
        var table = NewTable([.. columns.Select(c => _width * c.Weight / weight)]);
        Pad(table, 3);
        var head = table.AddRow();
        (head.HeadingFormat, head.Shading.Color, head.VerticalAlignment) = (true, Navy, VerticalAlignment.Bottom);
        // Words that follow a column of numbers keep a distance from them.
        for (var i = 1; i < columns.Count; i++)
            if (!columns[i].Right && columns[i - 1].Right) table.Columns[i].LeftPadding = 12;
        for (var i = 0; i < columns.Count; i++) Write(Paragraph(head[i], right: columns[i].Right), columns[i].Title, 8, true, Colors.White);

        foreach (var line in lines)
        {
            var row = Add(line, line.IsGroup);
            row.Borders.Bottom = new Border { Width = .5, Color = Line };
            if (!line.IsGroup) continue;
            row.Shading.Color = Tint;
            row.KeepWith = 1;
        }
        if (total is null)
        {
            table.Rows[^1].KeepWith = 0;
            return Space(6);
        }
        table.Rows[^1].KeepWith = 1; // a total is never alone on a page
        var sum = Add(total, true);
        sum.Borders.Top = new Border { Width = 1.25, Color = Navy };
        return Space(6);

        MigraDoc.DocumentObjectModel.Tables.Row Add(Row line, bool bold)
        {
            var row = table.AddRow();
            for (var i = 0; i < line.Cells.Length; i++)
            {
                var cell = line.Cells[i];
                Write(Paragraph(row[i], right: columns[i].Right), cell.Text, 8.5, bold || cell.Bold, Of(cell.Tone, bold ? Navy : Ink));
                if (cell.Sub is not null) Write(Paragraph(row[i], right: columns[i].Right), cell.Sub, 7.5, color: Muted);
            }
            return row;
        }
    }

    /// <summary>Compares sizes. <paramref name="full"/> is what a bar over the whole width means; otherwise it is the largest value.</summary>
    public Report Bars(IEnumerable<Bar> bars, decimal? full = null)
    {
        var shown = bars.ToList();
        var most = full ?? shown.Select(b => b.Value).DefaultIfEmpty().Max();
        if (most <= 0) return this;
        var (label, value) = (_width * .3, _width * .2);
        var space = _width - label - value - .4;
        var table = NewTable(label, space + .4, value);
        Pad(table, 2);
        table.Rows.VerticalAlignment = VerticalAlignment.Center;
        foreach (var bar in shown)
        {
            var row = table.AddRow();
            row.KeepWith = table.Rows.Count < shown.Count ? 1 : 0;
            Write(row[0].AddParagraph(), bar.Label, 8.5);
            row[1].Borders.Left = new Border { Width = .5, Color = Muted };
            row[1].Format.LeftIndent = 0;
            table.Columns[1].LeftPadding = 0;
            if (bar.Value > 0) Fill(row[1].AddTextFrame(), Math.Max(.03, space * (double)Math.Min(1, bar.Value / most)), BarThickness);
            Write(Paragraph(row[2], right: true), bar.Text, 8.5, true);
        }
        return Space(6);
    }

    /// <summary>Follows a value over time. Up to twelve columns carry their value; for more, the highest is named below.</summary>
    /// <param name="unit">What is counted, for the line below, for example "Net per day in USD".</param>
    /// <param name="full">Writes a value in full.</param>
    public Report Columns(IReadOnlyList<Bar> columns, string unit, Func<decimal, string> full)
    {
        if (columns.Count is < 2 or > 31 || columns.All(c => c.Value == 0)) return this;
        var (high, low) = (Math.Max(0, columns.Max(c => c.Value)), Math.Max(0, -columns.Min(c => c.Value)));
        var labelled = columns.Count <= 12;
        var each = _width / columns.Count;
        var table = NewTable([.. Enumerable.Repeat(each, columns.Count)]);
        (table.LeftPadding, table.RightPadding) = (0, 0);
        const double text = .5;
        double Size(decimal value) => ChartHeight * (double)(value / (high + low));

        var above = table.AddRow();
        (above.Height, above.HeightRule, above.VerticalAlignment, above.KeepWith) = (Cm(Size(high) + text), RowHeightRule.Exactly, VerticalAlignment.Bottom, low > 0 ? 2 : 1);
        above.Borders.Bottom = new Border { Width = .75, Color = Muted };
        var below = low > 0 ? table.AddRow() : null;
        if (below is not null) (below.Height, below.HeightRule) = (Cm(Size(low) + text), RowHeightRule.Exactly);
        var names = table.AddRow();
        // The first, the last and as many between them as there is room for.
        var step = (int)Math.Ceiling(columns.Count * 1.1 / _width);
        for (var i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            var thickness = Math.Min(.8, each * .7);
            var cell = column.Value >= 0 ? above[i] : below![i];
            if (labelled && column.Value >= 0) Write(Middle(cell), column.Text, 7.5);
            if (column.Value != 0)
            {
                // A shaded paragraph, because a text frame in a cell cannot be centred.
                var bar = cell.AddParagraph().Format;
                (bar.LeftIndent, bar.RightIndent, bar.Shading.Color) = (Cm((each - thickness) / 2), Cm((each - thickness) / 2), Blue);
                (bar.Font.Size, bar.LineSpacingRule, bar.LineSpacing) = (1, LineSpacingRule.Exactly, Cm(Math.Max(.05, Size(Math.Abs(column.Value)))));
            }
            if (labelled && column.Value < 0) Write(Middle(cell), column.Text, 7.5);
            if (i % step == 0) Write(Middle(names[i]), column.Label, 7, color: Muted);
        }
        var top = columns.MaxBy(c => c.Value)!;
        return Note(labelled ? $"{unit}." : $"{unit}. Highest: {full(top.Value)} on {top.Label}.");

        static Paragraph Middle(MigraDoc.DocumentObjectModel.Tables.Cell cell)
        {
            var paragraph = cell.AddParagraph();
            paragraph.Format.Alignment = ParagraphAlignment.Center;
            return paragraph;
        }
    }

    public Report Signatures(params string[] roles)
    {
        var table = NewTable([.. roles.SelectMany(_ => new[] { 7.0, 1.0 })]);
        var row = table.AddRow();
        (row.Height, row.VerticalAlignment) = (Cm(2.2), VerticalAlignment.Bottom);
        row.KeepWith = 1;
        var names = table.AddRow();
        for (var i = 0; i < roles.Length; i++)
        {
            names[2 * i].Borders.Top = new Border { Width = .75, Color = Ink };
            Write(Paragraph(names[2 * i], before: 2), roles[i], 8, color: Muted);
        }
        return this;
    }

    /// <summary>The finished PDF.</summary>
    public byte[] ToPdf()
    {
        if (_context.Issuer.DocumentFooter is { } footer)
        {
            var paragraph = _page.AddParagraph();
            (paragraph.Format.SpaceBefore, paragraph.Format.Borders.Top) = (16, new Border { Width = .5, Color = Line });
            paragraph.Format.Borders.DistanceFromTop = 5;
            Write(paragraph, footer, 8, color: Muted);
        }
        var renderer = new PdfDocumentRenderer { Document = _document, Language = "en" };
        renderer.RenderDocument();
        renderer.PdfDocument.ViewerPreferences.DisplayDocTitle = true;
        using var file = new MemoryStream();
        renderer.PdfDocument.Save(file, false);
        return file.ToArray();
    }

    // ── The frame ────────────────────────────────────────────────────────────

    private void AddLetterhead(string title, string reference, string? detail)
    {
        var hospital = _context.Issuer;
        var logo = Logo();
        // The logo within 3 by 2 cm, whatever its shape.
        var logoWidth = logo is { } l ? Math.Min(3, 2 * l.Width / l.Height) : 0;
        var left = logo is null ? .01 : logoWidth + .5;
        var table = NewTable(left, _width * .62 - left, _width * .38);
        (table.LeftPadding, table.RightPadding) = (0, 0);
        var row = table.AddRow();
        row.Borders.Bottom = new Border { Width = 2.25, Color = Gold };
        row.BottomPadding = 8;
        if (logo is { } image)
        {
            var picture = row[0].AddImage(image.Source);
            picture.LockAspectRatio = true;
            picture.Width = Cm(logoWidth);
        }

        var name = row[1];
        Write(name.AddParagraph(), hospital.Name, 14, true, Navy);
        foreach (var line in new[]
                 {
                     hospital.TradingName is { } trading ? $"Trading as {trading}" : null, hospital.PhysicalAddress,
                     hospital.PostalAddress is { } postal ? $"Postal: {postal}" : null,
                     Join(hospital.Phone, hospital.Email, hospital.Website),
                     Join(hospital.RegistrationNumber is { } r ? $"Reg. no. {r}" : null, hospital.TaxNumber is { } t ? $"Tax no. {t}" : null)
                 })
            if (!string.IsNullOrWhiteSpace(line)) Write(name.AddParagraph(), line, 8, color: Muted);

        Write(Paragraph(row[2], right: true), title, 16, true, Navy);
        Write(Paragraph(row[2], right: true, before: 2), reference, 10, true);
        if (detail is not null) Write(Paragraph(row[2], right: true), detail, 8, color: Muted);
        Space(10);

        static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));
    }

    private void AddRunningHead(string title, string reference)
    {
        var head = _page.Headers.Primary.AddParagraph();
        head.Format.Borders.Bottom = new Border { Width = .75, Color = Gold };
        head.Format.Borders.DistanceFromBottom = 3;
        head.Format.TabStops.AddTabStop(Cm(_width), TabAlignment.Right);
        Write(head, title, 8.5, true, Navy);
        Write(head, $"\u00a0\u00a0{reference}", 8.5);
        head.AddTab();
        Write(head, _context.Issuer.Name, 8, color: Muted);
    }

    private void AddFooter(HeaderFooter footer)
    {
        var line = footer.AddParagraph();
        (line.Format.Font.Size, line.Format.Font.Color) = (7.5, Muted);
        line.Format.Borders.Top = new Border { Width = .5, Color = Line };
        line.Format.Borders.DistanceFromTop = 4;
        line.Format.TabStops.AddTabStop(Cm(_width), TabAlignment.Right);
        Write(line, $"Made on {_context.DateAndTime(_context.Clock.UtcNow)}{(_context.PreparedBy is { } who ? $" by {who}" : "")}", 7.5, color: Muted);
        line.AddTab();
        line.AddText("Page ");
        line.AddPageField();
        line.AddText(" of ");
        line.AddNumPagesField();
    }

    /// <summary>A picture that cannot be read is left out: a document without a logo is better than none.</summary>
    private (string Source, double Width, double Height)? Logo()
    {
        if (_context.Logo is not { } file) return null;
        try
        {
            using var stream = new MemoryStream(file, 0, file.Length, false, true);
            using var image = XImage.FromStream(stream);
            return ($"base64:{Convert.ToBase64String(file)}", image.PixelWidth, image.PixelHeight);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static Unit Cm(double value) => Unit.FromCentimeter(value);

    private static Color Of(Tone tone, Color plain) => tone switch { Tone.Good => Good, Tone.Bad => Bad, _ => plain };

    private Table NewTable(params double[] widths)
    {
        var table = _page.AddTable();
        table.Borders.Visible = false;
        table.Rows.LeftIndent = 0;
        foreach (var width in widths) table.AddColumn(Cm(width));
        return table;
    }

    private static void Pad(Table table, double points) => (table.TopPadding, table.BottomPadding) = (points, points);

    private static Paragraph Paragraph(MigraDoc.DocumentObjectModel.Tables.Cell cell, bool right = false, double before = 0, double after = 0)
    {
        var paragraph = cell.AddParagraph();
        if (right) paragraph.Format.Alignment = ParagraphAlignment.Right;
        if (before > 0) paragraph.Format.SpaceBefore = before;
        if (after > 0) paragraph.Format.SpaceAfter = after;
        return paragraph;
    }

    private static void Fill(TextFrame bar, double width, double height)
    {
        (bar.Width, bar.Height) = (Cm(width), Cm(height));
        bar.FillFormat.Color = Blue;
    }

    /// <summary>Tables have no margin of their own.</summary>
    private Report Space(double points)
    {
        var space = _page.AddParagraph();
        (space.Format.LineSpacingRule, space.Format.LineSpacing) = (LineSpacingRule.Exactly, points);
        space.Format.Font.Size = 1;
        return this;
    }

    private static void Write(Paragraph paragraph, string text, double size = 9, bool bold = false, Color? color = null)
    {
        var first = true;
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            if (!first) paragraph.AddLineBreak();
            first = false;
            foreach (var (part, font) in DocumentFonts.Runs(Breakable(line)))
            {
                var run = paragraph.AddFormattedText();
                (run.Font.Name, run.Font.Size, run.Font.Bold, run.Font.Color) = (font, size, bold, color ?? Ink);
                run.AddText(part);
            }
        }
    }

    /// <summary>Lets very long words, such as references without spaces, continue on the next line, and drops control characters.</summary>
    private static string Breakable(string line)
    {
        line = string.Concat(line.Select(c => c == '\t' ? ' ' : c).Where(c => !char.IsControl(c)));
        return line.Split(' ').All(w => w.Length <= LongestWord) ? line
            : string.Join(' ', line.Split(' ').Select(w => w.Length <= LongestWord ? w : string.Join('\u00ad', w.Chunk(LongestWord / 2).Select(c => new string(c)))));
    }
}
