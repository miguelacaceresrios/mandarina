using System.Buffers.Binary;

namespace Mandarina.Core;

/// <summary>
/// Reconoce una foto por sus bytes, no por su nombre ni por lo que diga el navegador,
/// y lee su tamaño para reservarle el espacio en la página.
/// </summary>
public sealed record ImageFile(string ContentType, int Width, int Height)
{
    public static ImageFile? Read(ReadOnlySpan<byte> data)
    {
        var image = ReadPng(data) ?? ReadWebp(data) ?? ReadJpeg(data);
        return image is { Width: > 0 and <= 10_000, Height: > 0 and <= 10_000 } ? image : null;
    }

    private static ImageFile? ReadPng(ReadOnlySpan<byte> data) =>
        data.Length >= 24 && data.StartsWith(Png) && data[12..16].SequenceEqual("IHDR"u8)
            ? new("image/png", (int)BinaryPrimitives.ReadUInt32BigEndian(data[16..]), (int)BinaryPrimitives.ReadUInt32BigEndian(data[20..]))
            : null;

    private static ImageFile? ReadWebp(ReadOnlySpan<byte> data)
    {
        if (data.Length < 30 || !data.StartsWith("RIFF"u8) || !data[8..12].SequenceEqual("WEBP"u8)) return null;

        var chunk = data[12..16];
        if (chunk.SequenceEqual("VP8 "u8))
        {
            return new("image/webp", BinaryPrimitives.ReadUInt16LittleEndian(data[26..]) & 0x3fff, BinaryPrimitives.ReadUInt16LittleEndian(data[28..]) & 0x3fff);
        }

        if (chunk.SequenceEqual("VP8L"u8))
        {
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(data[21..]);
            return new("image/webp", (int)(bits & 0x3fff) + 1, (int)((bits >> 14) & 0x3fff) + 1);
        }

        return chunk.SequenceEqual("VP8X"u8)
            ? new("image/webp", (data[24] | data[25] << 8 | data[26] << 16) + 1, (data[27] | data[28] << 8 | data[29] << 16) + 1)
            : null;
    }

    private static ImageFile? ReadJpeg(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4 || data[0] != 0xff || data[1] != 0xd8) return null;

        // Una cadena de bloques: FF, tipo, largo. El tamaño está en el de tipo SOF.
        for (var at = 2; at + 9 < data.Length;)
        {
            if (data[at] != 0xff) return null;
            var marker = data[at + 1];
            if (marker == 0xff) { at++; continue; }
            if (marker is >= 0xc0 and <= 0xcf and not (0xc4 or 0xc8 or 0xcc))
            {
                return new("image/jpeg", BinaryPrimitives.ReadUInt16BigEndian(data[(at + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(data[(at + 5)..]));
            }

            at += 2 + BinaryPrimitives.ReadUInt16BigEndian(data[(at + 2)..]);
        }

        return null;
    }

    private static ReadOnlySpan<byte> Png => [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
}
