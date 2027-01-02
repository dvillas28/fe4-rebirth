namespace Fe4.Extractor.Tests;

public sealed class IpsPatchTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ExpansionUsesTheHeaderOfThePatchRegardlessOfTheInput(bool sourceHeader, bool patchHeader)
    {
        var source = new byte[1024];
        source[1] = 42;
        var original = new Rom(sourceHeader ? [.. new byte[512], .. source] : source);
        var shift = patchHeader ? 512 : 0;
        byte[] patch = [
            .. "PATCH"u8,
            .. Offset(shift + 2), 0, 3, 4, 5, 6,
            .. Offset(shift + 4), 0, 0, 0, 2, 7,
            .. Offset(shift + 2047), 0, 1, 8,
            .. "EOF"u8,
        ];

        var result = new IpsPatch(patch).Apply(original);

        var expected = new byte[2048];
        new byte[] { 42, 4, 5, 7, 7 }.CopyTo(expected, 1);
        expected[^1] = 8;
        Assert.Equal(new Rom(expected).Sha1, result.Sha1);
        Assert.Equal(0, original.Byte(0xC00002));
        Assert.Equal(42, original.Byte(0xC00001));
    }

    [Fact]
    public void EveryCutThroughALiteralOrRunFails()
    {
        byte[] patch = [.. "PATCH"u8, 1, 2, 3, 0, 2, 5, 6, 0, 0, 1, 0, 0, 1, 0, 9, .. "EOF"u8];
        for (var i = 0; i < patch.Length; i++)
        {
            Assert.Throws<RomException>(() => new IpsPatch(patch[..i]));
        }

        var result = new IpsPatch(patch).Apply(new Rom(new byte[1024]));
        Assert.Equal(6, result.FileBytes(0x010204, 1)[0]);
        Assert.Equal(9, result.FileBytes(256, 1)[0]);
        Assert.Equal(0, result.FileBytes(257, 1)[0]);
        Assert.Throws<RomException>(() => new IpsPatch([.. patch, 0]));
    }

    [Fact]
    public void EmptyInvalidOrOutOfBoundsRecordsFail()
    {
        Assert.Throws<RomException>(() => new IpsPatch("PATCHEOF"u8.ToArray()));
        Assert.Throws<RomException>(() => new IpsPatch([.. "PATCH"u8, 0, 0, 0, 0, 0, 0, 0, 3, .. "EOF"u8]));
        Assert.Throws<RomException>(() => new IpsPatch([.. "PATCH"u8, 255, 255, 255, 0, 2, 1, 2, .. "EOF"u8]));
        var runs = Enumerable.Repeat<byte[]>([0, 0, 0, 0, 0, 255, 255, 1], 257).SelectMany(run => run);
        Assert.Throws<RomException>(() => new IpsPatch([.. "PATCH"u8, .. runs, .. "EOF"u8]));
    }

    [Fact]
    public void WrongPatchWithoutAFileNameSaysWhichResultWasExpected()
    {
        var translation = ProjectNaga.Read([.. "PATCH"u8, 0, 0, 0, 0, 1, 7, .. "EOF"u8], "This file");
        var error = Assert.Throws<RomException>(() => translation.Resolve(new Rom(new byte[1024])));
        Assert.Contains(SupportedRoms.ProjectNagaSha1, error.Message);
        Assert.Contains("beta 7 .ips", error.Message);
        Assert.Contains("damaged IPS", Assert.Throws<RomException>(() => ProjectNaga.Read("bad"u8.ToArray(), "game.IPS")).Message);
    }

    private static byte[] Offset(int value) => [(byte)(value >> 16), (byte)(value >> 8), (byte)value];
}
