using System.Runtime.InteropServices;

namespace Fe4.Extractor.Tests;

public sealed class AudioExtractorTests(ExtractedDataFixture fixture) : IClassFixture<ExtractedDataFixture>
{
    [DllImport("fe4spc", EntryPoint = "render", CallingConvention = CallingConvention.Cdecl)]
    private static extern int Render(byte[] state, int size, byte[] uploads, int length,
        int command, [Out] short[] samples, int count);

    [Fact]
    public void NativeRendererEchoesACommandWithoutTheRom()
    {
        var state = new byte[0x10200];
        "SNES-SPC700 Sound File Data"u8.CopyTo(state);
        state[38] = 2;
        // Synthetic SPC700 loop at $0200: read port 0, echo it, branch back.
        new byte[] { 0xE4, 0xF4, 0xC4, 0xF4, 0x2F, 0xFA }.CopyTo(state, 0x300);
        var samples = new short[3200];
        Assert.Equal(0, Render(state, state.Length, [], 0, 6, samples, samples.Length));
    }

    [Fact]
    public void PrologueAudioRoundTripsAsStereoPcm()
    {
        var rom = fixture.Original;
        Assert.Equal(0x962C, rom.Word(0xF7945E));
        Assert.Equal(0xCB, rom.Word(0xF79632));
        Assert.Equal(0x96CC, rom.Word(0xF7947E));
        Assert.Equal(0xC8, rom.Word(0xF79A20));
        Assert.Equal(4, rom.Byte(0x88C1AA));
        Assert.Equal(0xA81E, rom.Word(0xF798F0));
        Assert.Equal(0xC9, rom.Word(0xF7A81E));
        Assert.Equal(0x21, rom.Word(0x9EB0EC));
        Assert.Equal(0xCB, rom.Word(0xF798E0));
        Assert.Equal(0xCB, rom.Word(0xF7989A));
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            new AudioExtractor(rom).Save(folder.FullName);
            var periods = new Dictionary<string, int>
            {
                ["prologue"] = 1797552,
                ["verdane"] = 1509941,
                ["allied"] = 990330,
                ["victory"] = 694684,
                ["world-map"] = 2199128,
                ["precombat"] = 589824,
                ["talk"] = 725933,
                ["death"] = 1398096,
                ["chapter-intro"] = 1677984,
                ["abduction"] = 507373,
                ["reinforcements"] = 590241,
                ["arvis"] = 1199147,
                ["ending"] = 1088899,
                ["town-grannvale"] = 1438045,
                ["town-verdane"] = 699051,
                ["title"] = 1451904,
                ["title-intro-end"] = 1451904,
                ["minimap-scroll"] = 16896,
                ["walk"] = 8704,
                ["march"] = 9728,
                ["ride"] = 10752,
                ["gallop"] = 10752,
                ["flight"] = 8704
            };
            string[] effects =
            [
                "text", "narration-text", "map-cursor", "menu-cursor", "confirm", "cancel", "exp-tick", "stat-gain",
                "menu-switch", "menu-open", "accept", "save-write", "invalid", "status-down", "status-up",
                "minimap-open", "minimap-close", "title-fade", "title-flash", "title-intro", "jugdral-history", "title-weapons", "title-name",
                "unit-previous", "unit-next", "transaction",
                "hit", "ranged", "fatal", "no-damage", "dodge", "critical", "skill",
                "cry-1", "cry-2", "cry-3", "raid", "destroyed", "fire-launch", "fire-impact",
                "village-fire", "heal", "recover", "valflame-orb", "valflame-impact", "siblings", "crit-arrival",
                "level-up", "obtained", "loss", "village-gold", "castle-taken",
                "sortie", "lovers", "game-over", "exp-start", "edain-event", "evans-event"
            ];
            Assert.Equal(periods.Count + effects.Length, folder.GetFiles("*.wav").Length);
            foreach (string name in periods.Keys.Concat(effects))
            {
                byte[] wav = File.ReadAllBytes(Path.Combine(folder.FullName, name + ".wav"));
                Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
                Assert.Equal(2, BitConverter.ToInt16(wav, 22));
                Assert.Equal(32000, BitConverter.ToInt32(wav, 24));
                bool loop = periods.TryGetValue(name, out int period);
                int offset = loop ? 112 : 44;
                Assert.True(wav.AsSpan(offset - 8, 4).SequenceEqual("data"u8));
                Assert.Equal(wav.Length - offset, BitConverter.ToInt32(wav, offset - 4));
                var samples = MemoryMarshal.Cast<byte, short>(wav.AsSpan(offset));
                Assert.True(samples.ContainsAnyExcept((short)0));
                if (loop)
                {
                    Assert.True(wav.AsSpan(36, 4).SequenceEqual("smpl"u8));
                    int start = BitConverter.ToInt32(wav, 88);
                    int end = BitConverter.ToInt32(wav, 92);
                    Assert.Equal(samples.Length / 2 - 1, end);
                    Assert.Equal(period, end + 1 - start);
                    Assert.InRange(start, 1, end - 1);
                    if (name == "prologue")
                    {
                        Assert.InRange(start, 5 * 32000, 7 * 32000);
                    }
                    int jump = name switch
                    {
                        "prologue" => 128,
                        // One in a hundred of its samples changes more than 1200 from the one before, so this is not heard as a click.
                        "precombat" => 640,
                        _ => 512
                    };
                    for (int c = 0; c < 2; c++)
                    {
                        Assert.InRange(Math.Abs(samples[start * 2 + c] - samples[end * 2 + c]), 0, jump);
                    }
                }
            }
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Theory]
    [InlineData(0xF7988B)] // How the history starts to load its song.
    [InlineData(0xF79890)] // And how it plays it.
    [InlineData(0xF7A68D)] // The first part of the song.
    public void AnUnknownSongOfTheHistoryStopsTheExtraction(int address)
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            Assert.Throws<RomException>(() => new AudioExtractor(fixture.Damaged(address, 0x7D)).SaveHistory(folder.FullName));
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Theory]
    [InlineData(0x8B9203)] // Which sound the narration asks for.
    [InlineData(0x9189D7)] // Where what that sound does is.
    [InlineData(0x9189F2)] // What it plays.
    public void UnknownSoundsOfTheNarratorStopTheExtraction(int address) =>
        Assert.Throws<RomException>(() => new AudioExtractor(fixture.Damaged(address, 0x7D)).CheckNarrationText());

    [Theory]
    [InlineData(0xF795EA)] // What the first song of the title does.
    [InlineData(0xF7AF2E)] // Which song starts when it is loaded.
    [InlineData(0x9BFBB9)] // The sound of the name.
    public void UnknownTitleSongsStopTheExtraction(int address)
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            Assert.Throws<RomException>(() => new AudioExtractor(fixture.Damaged(address, 0x7D)).SaveTitle(folder.FullName));
        }
        finally
        {
            folder.Delete(true);
        }
    }
}
