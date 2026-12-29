using System.Buffers.Binary;
using HospitalMS.Business.Models;
using HospitalMS.Business.Services;
using HospitalMS.Common.Money;
using HospitalMS.Common.Time;
using Microsoft.Extensions.Configuration;

namespace HospitalMS.Tests.UnitTests;

/// <summary>Small images, made by hand so that single bytes can be spoiled.</summary>
internal static class TestImages
{
    public static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    public static byte[] PngOf(uint width, uint height)
    {
        var file = (byte[])Png.Clone();
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(16), width);
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(20), height);
        return file;
    }

    public static byte[] JpegOf(ushort width, ushort height) =>
    [
        0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 0, 0,
        0xFF, 0xC0, 0, 11, 8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 1, 1, 0x11, 0,
        0xFF, 0xDA, 0, 8, 1, 1, 0, 0, 63, 0, 0x55, 0xFF, 0xD9
    ];
}

public sealed class HospitalProfileTests
{
    [Fact]
    public void ALogo_IsKnownByItsBytes()
    {
        Assert.Equal("image/png", LogoImage.Check(TestImages.Png));
        Assert.Equal("image/png", LogoImage.Check(TestImages.PngOf(2000, 2000)));
        Assert.Equal("image/jpeg", LogoImage.Check(TestImages.JpegOf(300, 200)));
    }

    public static TheoryData<string, byte[]> Refused() => new()
    {
        { "nothing", [] },
        { "SVG with a script", "<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>"u8.ToArray() },
        { "GIF", "GIF89a\x01\0\x01\0\0\0\0;"u8.ToArray() },
        { "only the start of a PNG", TestImages.Png[..30] },
        { "a page behind a PNG", [.. TestImages.Png, .. "<html></html>"u8] },
        { "a page behind a JPEG", [.. TestImages.JpegOf(10, 10), .. "<html></html>"u8] },
        { "a JPEG without a size", [0xFF, 0xD8, 0xFF, 0xDA, 0, 2, 0xFF, 0xD9] },
        { "a PNG that is too wide", TestImages.PngOf(2001, 10) },
        { "a PNG that claims to be enormous", TestImages.PngOf(uint.MaxValue, uint.MaxValue) },
        { "an empty PNG", TestImages.PngOf(0, 10) },
        { "a JPEG that is too high", TestImages.JpegOf(10, 2001) },
        { "too many bytes", new byte[LogoImage.MaxBytes + 1] }
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void AnythingElse_IsRefused(string what, byte[] file) =>
        Assert.True(Record.Exception(() => LogoImage.Check(file)) is ArgumentException, what);

    [Fact]
    public void Amounts_AreWrittenTheSameEverywhere_AndNeverLoseAFraction()
    {
        Assert.Equal("USD\u00a01,234.50", HospitalCurrency.Format(1234.5m, "USD"));
        Assert.Equal("ZAR\u00a0-3.00", HospitalCurrency.Format(-3, "ZAR"));
        Assert.Equal("1,234.50", HospitalCurrency.Format(1234.5m, null));
        Assert.Equal("JPY\u00a01,234", HospitalCurrency.Format(1234m, "JPY"));
        Assert.Equal("JPY\u00a01,234.50", HospitalCurrency.Format(1234.5m, "JPY"));
        Assert.All(HospitalCurrency.All.Keys, code => Assert.Matches("^[A-Z]{3}$", code));
    }

    [Fact]
    public void Dates_KeepTheirFormat_UntilTheHospitalChoosesAnother()
    {
        var at = new DateTime(2027, 3, 5, 14, 7, 0);
        var clock = new HospitalClock();
        Assert.Equal("5 Mar 2027, 14:07", at.ToString(clock.DateTimeFormat));
        Assert.Equal("5 March 2027", at.ToString(clock.LongDateFormat));

        clock = new HospitalClock(dateFormat: "dd'/'MM'/'yyyy", timeFormat: "h:mm tt");
        Assert.StartsWith("05/03/2027, 2:07", at.ToString(clock.DateTimeFormat));
        Assert.Equal("05/03/2027", at.ToString(clock.LongDateFormat));
    }

    [Fact]
    public void SavedRules_ThatCannotBeRight_CountAsNotSet()
    {
        var defaults = AppointmentPolicy.Default with { SlotMinutes = 20 };
        var rules = HospitalSettingsService.ReadPolicy(new Dictionary<string, string?>
        {
            ["Appointments.DurationMinutes"] = "45", ["Appointments.BookingHorizonDays"] = "-5",
            ["Appointments.CancellationNoticeHours"] = "soon", ["Appointments.RescheduleNoticeHours"] = "0"
        }, defaults);
        Assert.Equal(new AppointmentPolicy(45, 180, 2, 0, 20), rules);
    }

    [Fact]
    public async Task StoredFiles_AreOnlyFoundInTheirFolder()
    {
        var folder = Directory.CreateTempSubdirectory("hms-files-");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "outside.txt"), "secret");
            var files = new LocalFileStorageService(new ConfigurationBuilder()
                .AddInMemoryCollection([new("FileStorage:BasePath", Path.Combine(folder.FullName, "files"))]).Build());
            var name = await files.UploadAsync(new MemoryStream([1, 2, 3]), "../../evil.png", "image/png");
            Assert.Matches("^[0-9a-f]{32}\\.png$", name);
            await using (var stored = await files.DownloadAsync(name)) Assert.Equal(3, stored.Length);
            foreach (var wrong in new[] { "../outside.txt", "/etc/passwd", "a\\b", "..", "" })
            {
                await Assert.ThrowsAsync<ArgumentException>(() => files.DownloadAsync(wrong));
                await Assert.ThrowsAsync<ArgumentException>(() => files.DeleteAsync(wrong));
            }
            await files.DeleteAsync(name);
            await Assert.ThrowsAsync<FileNotFoundException>(() => files.DownloadAsync(name));
        }
        finally { folder.Delete(recursive: true); }
    }
}
