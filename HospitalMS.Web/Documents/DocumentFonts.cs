using System.Buffers.Binary;
using System.Text;
using PdfSharp.Fonts;

namespace HospitalMS.Web.Documents;

/// <summary>
/// The fonts of all PDF documents, which are part of the program. Characters that the main font lacks, such as "≥" in a
/// laboratory reference, are taken from a second one instead of being printed as an empty box.
/// </summary>
internal sealed class DocumentFonts : IFontResolver
{
    public const string Main = "Noto Sans";
    public const string Fallback = "DejaVu Sans";

    private const string Regular = "NotoSans-Regular", Bold = "NotoSans-Bold", Second = "DejaVuSans";

    private static readonly Dictionary<string, byte[]> Files = new[] { Regular, Bold, Second }.ToDictionary(name => name, Read);
    private static readonly HashSet<int> InMain = Characters(Files[Regular]), InSecond = Characters(Files[Second]);

    private static readonly Lazy<bool> Installed = new(() =>
    {
        GlobalFontSettings.FontResolver = new DocumentFonts();
        return true;
    });

    public static void Install() => _ = Installed.Value;

    public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
        familyName == Fallback ? new FontResolverInfo(Second, isBold, isItalic) : new FontResolverInfo(isBold ? Bold : Regular, false, isItalic);

    public byte[] GetFont(string faceName) => Files[faceName];

    /// <summary>Splits a text into parts that one font can show.</summary>
    public static IEnumerable<(string Text, string Font)> Runs(string text)
    {
        var run = new StringBuilder();
        var font = Main;
        foreach (var rune in text.EnumerateRunes())
        {
            // Spaces stay with the word before them, and what neither font has stays in the main one.
            var needed = Rune.IsWhiteSpace(rune) ? font : !InMain.Contains(rune.Value) && InSecond.Contains(rune.Value) ? Fallback : Main;
            if (needed != font && run.Length > 0)
            {
                yield return (run.ToString(), font);
                run.Clear();
            }
            font = needed;
            run.Append(rune.ToString());
        }
        if (run.Length > 0) yield return (run.ToString(), font);
    }

    private static byte[] Read(string name)
    {
        using var stream = typeof(DocumentFonts).Assembly.GetManifestResourceStream($"Fonts/{name}.ttf")!;
        var file = new byte[stream.Length];
        stream.ReadExactly(file);
        return file;
    }

    /// <summary>The characters a TrueType font has, from the segments (format 4) of its "cmap" table.</summary>
    private static HashSet<int> Characters(byte[] font)
    {
        int U16(int at) => BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(at));
        int U32(int at) => (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(at));

        var record = Enumerable.Range(0, U16(4)).Select(i => 12 + 16 * i).First(at => Encoding.ASCII.GetString(font, at, 4) == "cmap");
        var cmap = U32(record + 8);
        var table = Enumerable.Range(0, U16(cmap + 2)).Select(i => cmap + U32(cmap + 4 + 8 * i + 4)).First(at => U16(at) == 4);
        var size = U16(table + 6); // twice the number of segments
        var found = new HashSet<int>();
        for (var i = 0; i < size; i += 2)
        {
            var (last, first) = (U16(table + 14 + i), U16(table + 16 + size + i));
            var (delta, at) = (U16(table + 16 + 2 * size + i), table + 16 + 3 * size + i);
            for (var c = first; c <= last && c != 0xFFFF; c++)
            {
                var glyph = U16(at) == 0 ? c + delta : U16(at + U16(at) + 2 * (c - first)) is var g and not 0 ? g + delta : 0;
                if ((glyph & 0xFFFF) != 0) found.Add(c);
            }
        }
        return found;
    }
}
