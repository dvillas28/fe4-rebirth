using System.IO.Compression;

namespace Fe4.Extractor.Tests;

public class RomTests
{
    private const int BankSize = 0x10000;

    [Fact]
    public void CopierHeaderIsRemoved()
    {
        var image = Image();
        byte[] withHeader = [.. new byte[512], .. image];

        Assert.Equal(new Rom(image).Sha1, new Rom(withHeader).Sha1);
        Assert.Equal(0x12, new Rom(withHeader).Byte(0xC08000));
    }

    [Fact]
    public void MirroredBanksReadTheSameByte()
    {
        var rom = new Rom(Image());

        Assert.Equal(rom.Byte(0xC08000), rom.Byte(0x808000));
        Assert.Equal(0x3412, rom.Word(0x808000));
    }

    [Fact]
    public void LargerRomsHaveMoreBanks()
    {
        var image = new byte[0x410000];
        image[0x40_0123] = 7;

        Assert.Equal(7, new Rom(image).Byte(0x400123));
    }

    [Theory]
    [InlineData(0x400000)]
    [InlineData(0x7E0000)]
    [InlineData(0x800000)]
    [InlineData(0xC10000)]
    public void AddressesOutsideTheRomAreRejected(int address)
    {
        var rom = new Rom(Image());

        Assert.Throws<RomException>(() => rom.Byte(address));
    }

    [Fact]
    public void ZipWithOneRomIsOpened()
    {
        WithZip(["readme.txt", "game.smc"], path => Assert.Equal(new Rom(Image()).Sha1, Rom.Open(path).Sha1));
    }

    [Fact]
    public void ZipWithSeveralRomsIsRejected()
    {
        WithZip(["one.smc", "two.sfc"], path => Assert.Throws<RomException>(() => Rom.Open(path)));
    }

    [Fact]
    public void UnsupportedRomIsRejected()
    {
        WithZip(["game.smc"], path => Assert.Throws<RomException>(() => SupportedRoms.OpenJapanese(path)));
    }

    [Fact]
    public void FilesWithoutANameAreReadByWhatTheyHave()
    {
        Assert.Equal(new Rom(Image()).Sha1, Rom.Read(Image()).Sha1);
        WithZip(["readme.txt", "game.smc"], path => Assert.Equal(new Rom(Image()).Sha1, Rom.Read(File.ReadAllBytes(path)).Sha1));
        WithZip(["one.smc", "two.sfc"], path => Assert.Throws<RomException>(() => Rom.Read(File.ReadAllBytes(path))));
    }

    [Fact]
    public void DamagedZipSaysWhatToDo()
    {
        WithZip(["game.smc"], path =>
        {
            var whole = File.ReadAllBytes(path);
            Assert.Contains("copy it again", Assert.Throws<RomException>(() => Rom.Read(whole[..(whole.Length / 2)])).Message, StringComparison.OrdinalIgnoreCase);
            File.WriteAllBytes(path, whole[..(whole.Length / 2)]);
            Assert.Contains(path, Assert.Throws<RomException>(() => Rom.Open(path)).Message);
        });
    }

    [Fact]
    public void WrongRomSaysWhatWasExpected()
    {
        var rom = new Rom(Image());
        var japanese = Assert.Throws<RomException>(() => SupportedRoms.Japanese(rom, "This file"));
        Assert.Contains("This file is not the Japanese 1.0 ROM", japanese.Message);
        Assert.Contains(SupportedRoms.JapaneseSha1, japanese.Message);
        Assert.Contains(SupportedRoms.ProjectNagaSha1, Assert.Throws<RomException>(() => SupportedRoms.English(rom, "This file")).Message);
    }

    private static byte[] Image()
    {
        var image = new byte[BankSize];
        image[0x8000] = 0x12;
        image[0x8001] = 0x34;
        return image;
    }

    private static void WithZip(string[] entries, Action<string> test)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.zip");
        try
        {
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                foreach (var entry in entries)
                {
                    using var stream = zip.CreateEntry(entry).Open();
                    stream.Write(Image());
                }
            }

            test(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
