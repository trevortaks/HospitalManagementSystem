using System.Buffers.Binary;

namespace HospitalMS.Business.Services;

/// <summary>
/// Decides from the bytes, never from the name or type a browser sends, whether a file is a PNG or JPEG of a
/// sensible size. SVG is refused because it can contain scripts.
/// </summary>
public static class LogoImage
{
    public const int MaxBytes = 512 * 1024;
    public const int MaxPixels = 2000;

    /// <summary>"image/png" or "image/jpeg".</summary>
    /// <exception cref="ArgumentException">It is something else, damaged or too large.</exception>
    public static string Check(ReadOnlySpan<byte> file)
    {
        if (file.Length > MaxBytes) throw new ArgumentException($"The logo can be at most {MaxBytes / 1024} KB.");
        var (type, width, height) = ReadPng(file) ?? ReadJpeg(file)
            ?? throw new ArgumentException("The logo must be a PNG or JPEG image.");
        if (width is < 1 or > MaxPixels || height is < 1 or > MaxPixels)
            throw new ArgumentException($"The logo can be at most {MaxPixels} by {MaxPixels} pixels.");
        return type;
    }

    public static string Extension(string contentType) => contentType == "image/png" ? ".png" : ".jpg";

    /// <summary>Goes through all chunks: the header first, some image data, and nothing after the end.</summary>
    private static (string, int, int)? ReadPng(ReadOnlySpan<byte> file)
    {
        if (!file.StartsWith((ReadOnlySpan<byte>)[0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A])) return null;
        var (at, width, height, hasData) = (8, 0u, 0u, false);
        while (file.Length - at >= 12)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(file[at..]);
            if (length > file.Length - at - 12) return null;
            var type = file.Slice(at + 4, 4);
            if (at == 8)
            {
                if (!type.SequenceEqual("IHDR"u8) || length != 13) return null;
                width = BinaryPrimitives.ReadUInt32BigEndian(file[(at + 8)..]);
                height = BinaryPrimitives.ReadUInt32BigEndian(file[(at + 12)..]);
            }
            hasData |= type.SequenceEqual("IDAT"u8);
            at += 12 + (int)length;
            if (type.SequenceEqual("IEND"u8))
                return hasData && at == file.Length ? ("image/png", (int)Math.Min(width, int.MaxValue), (int)Math.Min(height, int.MaxValue)) : null;
        }
        return null;
    }

    /// <summary>Goes through the segments up to the image data, and finds the size on the way.</summary>
    private static (string, int, int)? ReadJpeg(ReadOnlySpan<byte> file)
    {
        if (file.Length < 4 || file[0] != 0xFF || file[1] != 0xD8 || file[^2] != 0xFF || file[^1] != 0xD9) return null;
        (int Width, int Height)? size = null;
        for (var at = 2; at + 4 <= file.Length;)
        {
            if (file[at] != 0xFF) return null;
            var marker = file[at + 1];
            if (marker == 0xFF) { at++; continue; } // padding
            var length = BinaryPrimitives.ReadUInt16BigEndian(file[(at + 2)..]);
            if (length < 2 || at + 2 + length > file.Length) return null;
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                if (length < 8) return null;
                size = (BinaryPrimitives.ReadUInt16BigEndian(file[(at + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(file[(at + 5)..]));
            }
            if (marker == 0xDA) return size is { } s ? ("image/jpeg", s.Width, s.Height) : null;
            at += 2 + length;
        }
        return null;
    }
}
