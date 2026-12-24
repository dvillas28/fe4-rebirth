namespace Fe4.Extractor.Tests;

public class DecompressorTests
{
    private const int Start = 0xC00000;

    [Theory]
    [InlineData("02 AA BB CC FF", "AA BB CC")]
    [InlineData("51 01 02 FF", "01 01 02 02")]
    [InlineData("60 AA 01 02 FF", "AA 01 AA 02")]
    [InlineData("70 AA 01 02 FF", "01 AA 02 AA")]
    [InlineData("E0 02 AA FF", "AA AA AA AA AA")]
    [InlineData("F1 AA FF", "AA AA AA AA")]
    [InlineData("00 AA FE", "AA")]
    public void BytesAreCopiedAndRepeated(string stream, string expected) => AssertUnpacks(expected, stream);

    [Theory]
    [InlineData("41 15 12 30 FF", "15 25 35")]
    [InlineData("41 05 12 30 FF", "51 52 53")]
    [InlineData("40 9A 12 FF", "A0 10 20")]
    [InlineData("40 8A 12 FF", "0A 01 02")]
    [InlineData("40 DA 12 FF", "AF 1F 2F")]
    [InlineData("40 CA 12 FF", "FA F1 F2")]
    public void NibblesAreJoinedWithTheSharedOne(string stream, string expected) => AssertUnpacks(expected, stream);

    [Theory]
    [InlineData("01 AA BB 84 02 FF")]
    [InlineData("01 AA BB C0 80 02 FF")]
    public void OutputIsCopiedEvenWhenItOverlaps(string stream) => AssertUnpacks("AA BB AA BB AA", stream);

    [Theory]
    [InlineData("01 AA BB F8 00 03 FF")]
    [InlineData("01 AA BB FC 03 FF")]
    public void StreamIsRereadAndResumed(string stream) => AssertUnpacks("AA BB AA BB", stream);

    [Fact]
    public void RereadCanEndHalfwayThroughACommand() =>
        AssertUnpacks("AA BB CC DD AA BB 11 22", "03 AA BB CC DD FC 05 11 22 FF");

    [Theory]
    [InlineData(0xC07FFE, 0xC10000)]
    [InlineData(0xC0FFFE, 0xC18000)]
    [InlineData(0x80FFFE, 0xC18000)]
    public void StreamContinuesInTheSameHalfOfTheNextBank(int start, int next)
    {
        var image = new byte[0x20000];
        Hex("01 AA").CopyTo(image, start & 0x3FFFFF);
        // Rereads the three bytes around the boundary, and comes back.
        Hex("BB FC 03 FF").CopyTo(image, next & 0x3FFFFF);

        Assert.Equal(Hex("AA BB AA BB"), Decompressor.Decompress(new Rom(image), start, 4));
    }

    [Theory]
    [InlineData("00 AA 80 02 FF", 3, "copies from")]
    [InlineData("00 AA 80 00 FF", 3, "copies from")]
    [InlineData("02 AA BB CC FF", 2, "more than 2")]
    [InlineData("02 AA BB CC FF", 4, "3 bytes instead of 4")]
    [InlineData("FC 00", 4, "never ends")]
    public void DamagedStreamIsRejected(string stream, int size, string problem)
    {
        var error = Assert.Throws<RomException>(() => Decompressor.Decompress(RomWith(stream), Start, size));

        Assert.Contains(problem, error.Message);
    }

    [Fact]
    public void StreamCutByTheEndOfTheRomIsRejected()
    {
        var image = new byte[0x8000];
        image[0x7FFF] = 0x3F;

        Assert.Throws<RomException>(() => Decompressor.Decompress(new Rom(image), 0xC07FFF, 64));
    }

    private static void AssertUnpacks(string expected, string stream)
    {
        var bytes = Hex(expected);

        Assert.Equal(bytes, Decompressor.Decompress(RomWith(stream), Start, bytes.Length));
    }

    private static Rom RomWith(string stream)
    {
        var image = new byte[0x8000];
        Hex(stream).CopyTo(image, 0);
        return new Rom(image);
    }

    private static byte[] Hex(string text) => Convert.FromHexString(text.Replace(" ", ""));
}
