using System.Buffers.Binary;
using System.IO.Compression;

namespace Fe4.Extractor;

/// <summary>Writes pictures as 8-bit RGBA PNG files.</summary>
public static class PngWriter
{
    private const int BytesPerPixel = 4;

    private static readonly uint[] CrcTable = BuildCrcTable();

    public static void Write(Image image, string path)
    {
        using var file = File.Create(path);
        Write(image, file);
    }

    public static void Write(Image image, Stream output)
    {
        output.Write([0x89, .. "PNG\r\n"u8, 0x1A, (byte)'\n']);

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, image.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), image.Height);
        header[8] = 8; // Bits per channel.
        header[9] = 6; // RGBA.
        WriteChunk(output, "IHDR"u8, header);
        WriteChunk(output, "IDAT"u8, CompressPixels(image));
        WriteChunk(output, "IEND"u8, []);
    }

    private static byte[] CompressPixels(Image image)
    {
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize))
        {
            // Each row starts with its filter: 0, none.
            var row = new byte[1 + image.Width * BytesPerPixel];
            for (var y = 0; y < image.Height; y++)
            {
                for (var x = 0; x < image.Width; x++)
                {
                    var pixel = image[x, y];
                    var at = 1 + x * BytesPerPixel;
                    row[at] = pixel.Red;
                    row[at + 1] = pixel.Green;
                    row[at + 2] = pixel.Blue;
                    row[at + 3] = pixel.Alpha;
                }

                zlib.Write(row);
            }
        }

        return compressed.ToArray();
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        output.Write(number);
        output.Write(type);
        output.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, ~UpdateCrc(UpdateCrc(uint.MaxValue, type), data));
        output.Write(number);
    }

    private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (var value in data)
        {
            crc = CrcTable[(byte)(crc ^ value)] ^ crc >> 8;
        }

        return crc;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            var crc = i;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? 0xEDB88320 ^ crc >> 1 : crc >> 1;
            }

            table[i] = crc;
        }

        return table;
    }
}
