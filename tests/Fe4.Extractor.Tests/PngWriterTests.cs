using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Fe4.Extractor.Tests;

public class PngWriterTests
{
    [Fact]
    public void PixelsCanBeReadBack()
    {
        var image = new Image(3, 2)
        {
            [0, 0] = new Rgba(1, 2, 3, 255),
            [2, 1] = new Rgba(4, 5, 6, 255),
        };
        using var file = new MemoryStream();

        PngWriter.Write(image, file);

        var bytes = file.ToArray();
        Assert.Equal([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], bytes[..8]);
        var chunks = Chunks(bytes.AsSpan(8));
        Assert.Equal(["IHDR", "IDAT", "IEND"], chunks.Select(chunk => chunk.Type));
        Assert.Equal([0, 0, 0, 3, 0, 0, 0, 2, 8, 6, 0, 0, 0], chunks[0].Data);
        Assert.Equal(
            [
                0, 1, 2, 3, 255, 0, 0, 0, 0, 0, 0, 0, 0,
                0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 5, 6, 255,
            ],
            Inflate(chunks[1].Data));
    }

    [Fact]
    public void ChunksEndWithTheirChecksum()
    {
        using var file = new MemoryStream();

        PngWriter.Write(new Image(1, 1), file);

        // The last chunk is always the same, and so is its published checksum.
        Assert.Equal("0000000049454E44AE426082", Convert.ToHexString(file.ToArray()[^12..]));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(0, 2)]
    [InlineData(-1, 1)]
    public void PixelOutsideThePictureIsRejected(int x, int y) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Image(3, 2)[x, y]);

    private static List<(string Type, byte[] Data)> Chunks(ReadOnlySpan<byte> bytes)
    {
        var chunks = new List<(string, byte[])>();
        while (!bytes.IsEmpty)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(bytes);
            chunks.Add((Encoding.ASCII.GetString(bytes.Slice(4, 4)), bytes.Slice(8, length).ToArray()));
            bytes = bytes[(length + 12)..];
        }

        return chunks;
    }

    private static byte[] Inflate(byte[] data)
    {
        using var zlib = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }
}
