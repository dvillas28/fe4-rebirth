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
    public void PrologueAndMenuEffectsRoundTripAsStereoPcm()
    {
        var rom = fixture.Original;
        Assert.Equal(0x962C, rom.Word(0xF7945E));
        Assert.Equal(0xCB, rom.Word(0xF79632));
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            new AudioExtractor(rom).Save(folder.FullName);
            foreach (string name in new[] { "map-cursor", "menu-cursor", "confirm", "cancel", "prologue" })
            {
                byte[] wav = File.ReadAllBytes(Path.Combine(folder.FullName, name + ".wav"));
                Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
                Assert.Equal(2, BitConverter.ToInt16(wav, 22));
                Assert.Equal(32000, BitConverter.ToInt32(wav, 24));
                int offset = name == "prologue" ? 112 : 44;
                Assert.True(wav.AsSpan(offset - 8, 4).SequenceEqual("data"u8));
                Assert.Equal(wav.Length - offset, BitConverter.ToInt32(wav, offset - 4));
                var samples = MemoryMarshal.Cast<byte, short>(wav.AsSpan(offset));
                Assert.True(samples.ContainsAnyExcept((short)0));
                if (name == "prologue")
                {
                    Assert.True(wav.AsSpan(36, 4).SequenceEqual("smpl"u8));
                    int start = BitConverter.ToInt32(wav, 88);
                    int end = BitConverter.ToInt32(wav, 92);
                    Assert.Equal(samples.Length / 2 - 1, end);
                    Assert.InRange(end + 1 - start, 1797520, 1797584);
                    Assert.InRange(start, 5 * 32000, 7 * 32000);
                    for (int c = 0; c < 2; c++)
                    {
                        Assert.InRange(Math.Abs(samples[start * 2 + c] - samples[end * 2 + c]), 0, 128);
                    }
                }
            }
        }
        finally
        {
            folder.Delete(true);
        }
    }
}
