using System.IO.Compression;
using System.Text;
using HospitalMS.Business.Services;

namespace HospitalMS.Tests.UnitTests;

/// <summary>Layouts as medical aids use them, with invented codes and amounts.</summary>
public sealed class TariffFileTests
{
    [Fact]
    public void PlansCategoriesAndContinuedLines_AreRead()
    {
        var file = Csv("""
            ,,,,2024-10-01,,
            ,,,,ZiG,ZiG,ZiG
            Tarrif Code,Description,Tarrif Category,Sub-Category, STANDARD  , IDEAL  , EXECUTIVE  
            10000,Drainage of cyst- one lesion,SKIN,Incision,100.5,100.5,120.6
            10001,second lesion,SKIN,Incision,50,50,60
            15000,Skin graft,SKIN,Grafts,BR,BR,BR
            15001,with lower case but another category,SKIN,Other,"1,250.25","1,250.25","1,250.25"
            """);

        Assert.Equal(["Standard", "Ideal", "Executive"], file.Plans);
        Assert.Equal(["10000", "10001", "15000", "15001"], file.Rows.Select(r => r.Code));
        Assert.Equal((100.5m, "SKIN · Incision"), (file.Rows[0].Amount, file.Rows[0].Category));
        Assert.Equal(120.6m, Assert.Single(file.Rows[0].PlanAmounts, p => p.Key == "Executive").Value);
        Assert.Equal("Drainage of cyst- one lesion", file.Rows[1].Continues);
        Assert.Equal((null, "BR"), (file.Rows[2].Amount, file.Rows[2].Note));
        Assert.Null(file.Rows[3].Continues);
        Assert.Equal(1250.25m, file.Rows[3].Amount);
        Assert.Empty(file.Rows[3].PlanAmounts);
        Assert.Empty(file.Remarks);
    }

    [Fact]
    public void Headings_ZerosAndRowsWithoutACode()
    {
        var file = Csv("""
            CODE,DESCRTIPTION,Amount
            ,CONSULTATIONS,
            '05252,At rooms,374.997
            05259,Lodger,0
            ,TREATMENT,0
            05261,Routine,Cost + 40%
            ,Forgotten code,25
            05261,Routine,Cost + 40%
            """);

        Assert.Equal([("05252", "CONSULTATIONS"), ("05259", "CONSULTATIONS"), ("05261", "TREATMENT")], file.Rows.Select(r => (r.Code, r.Category!)));
        Assert.Equal([(374.997m, null), (null, null), (null, "Cost + 40%")], file.Rows.Select(r => (r.Amount, r.Note)));
        Assert.Contains("row 7 has an amount but no code: Forgotten code", Assert.Single(file.Remarks));
        Assert.Empty(file.Plans);
    }

    [Fact]
    public void ACodeWithTwoMeanings_KeepsBoth() =>
        Assert.Equal([10m, 20m], Csv("Code,Description,Fee\n8161,Guard,10\n8161,Fluoride,20").Rows.Select(r => r.Amount!.Value));

    [Theory]
    [InlineData("CODE,DESCRIPTION,MEDICINE_SCHEDULE\n26179,Tablets,1\n26180,Syrup,2")] // numbers, but no amounts
    [InlineData("Name,Fee\nBed,10")]
    [InlineData("")]
    public void FilesWithoutCodesOrAmounts_AreRefused(string text) => Assert.Throws<ArgumentException>(() => Csv(text));

    [Fact]
    public void OtherFiles_AreRefused()
    {
        Assert.Throws<ArgumentException>(() => TariffFile.Read("%PDF-1.4"u8.ToArray(), "tariff.pdf"));
        Assert.Throws<ArgumentException>(() => TariffFile.Read("not a workbook"u8.ToArray(), "tariff.xlsx"));
    }

    [Fact]
    public void Workbook_KeepsZerosInFrontAndSkipsHiddenSheets()
    {
        var file = TariffFile.Read(Workbook(), "wards.xlsx");

        var row = Assert.Single(file.Rows);
        Assert.Equal(("02003", 7091.2452m, "Suite, grade A"), (row.Code, row.Amount!.Value, row.Description));
    }

    private static TariffFileContent Csv(string text) => TariffFile.Read(Encoding.UTF8.GetBytes(text), "tariff.csv");

    /// <summary>A hidden sheet with an old price, then a visible one whose code is the number 2003 shown as 02003.</summary>
    private static byte[] Workbook()
    {
        const string main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string package = "http://schemas.openxmlformats.org/package/2006/relationships";
        string Text(string at, string value) => $"<c r=\"{at}\" t=\"inlineStr\"><is><t>{value}</t></is></c>";
        string Sheet(string code, string amount) => $"""
            <worksheet xmlns="{main}"><sheetData>
            <row r="1">{Text("A1", "Code")}{Text("B1", "Description")}{Text("C1", "Grade")}{Text("D1", "ZiG")}</row>
            <row r="2"><c r="A2" s="1"><v>{code}</v></c>{Text("B2", "Suite")}{Text("C2", "A")}<c r="D2"><v>{amount}</v></c></row>
            </sheetData></worksheet>
            """;
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string name, string xml)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(xml);
            }
            Add("[Content_Types].xml", """
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="xml" ContentType="application/xml"/>
                <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/></Types>
                """);
            Add("_rels/.rels", $"""<Relationships xmlns="{package}"><Relationship Id="r1" Type="{rel}/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
            Add("xl/workbook.xml", $"""<workbook xmlns="{main}" xmlns:r="{rel}"><sheets><sheet name="2012" sheetId="1" state="hidden" r:id="r1"/><sheet name="Now" sheetId="2" r:id="r2"/></sheets></workbook>""");
            Add("xl/_rels/workbook.xml.rels", $"""
                <Relationships xmlns="{package}"><Relationship Id="r1" Type="{rel}/worksheet" Target="worksheets/sheet1.xml"/>
                <Relationship Id="r2" Type="{rel}/worksheet" Target="worksheets/sheet2.xml"/><Relationship Id="r3" Type="{rel}/styles" Target="styles.xml"/></Relationships>
                """);
            Add("xl/styles.xml", $"""<styleSheet xmlns="{main}"><numFmts count="1"><numFmt numFmtId="164" formatCode="00000"/></numFmts><cellXfs count="2"><xf numFmtId="0"/><xf numFmtId="164" applyNumberFormat="1"/></cellXfs></styleSheet>""");
            Add("xl/worksheets/sheet1.xml", Sheet("2003", "30"));
            Add("xl/worksheets/sheet2.xml", Sheet("2003", "7091.245219584403"));
        }
        return stream.ToArray();
    }
}
