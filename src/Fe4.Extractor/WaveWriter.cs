using System.Runtime.InteropServices;

namespace Fe4.Extractor;

internal static class WaveWriter
{
    public static void Save(string path, short[] samples, bool music)
    {
        // In the prologue recording the intro ends before 5 s. Match two
        // corresponding quiet crossings one measured period apart.
        int start = 0;
        int end = samples.Length / 2;
        if (music)
        {
            const int period = 5617 * 320;
            int best = int.MaxValue;
            for (int i = 6 * 32000; i < 7 * 32000; i++)
            {
                int score = 0;
                for (int k = -4; k < 4; k++)
                {
                    score += Math.Abs(samples[2 * i + k] - samples[2 * (i + period) + k]);
                }

                if (score < best)
                {
                    best = score;
                    start = i;
                    end = i + period;
                }
            }
        }
        else
        {
            end = Array.FindLastIndex(samples, value => value != 0) / 2 + 1;
        }

        using var file = new BinaryWriter(File.Create(path));
        file.Write("RIFF"u8);
        file.Write(36 + end * 4 + (music ? 68 : 0));
        file.Write("WAVEfmt "u8);
        file.Write(16);
        file.Write((short)1);
        file.Write((short)2);
        file.Write(32000);
        file.Write(128000);
        file.Write((short)4);
        file.Write((short)16);
        if (music)
        {
            file.Write("smpl"u8);
            file.Write(60);
            foreach (int field in new[] { 0, 0, 31250, 60, 0, 0, 0, 1, 0, 0, 0, start, end - 1, 0, 0 })
            {
                file.Write(field);
            }
        }

        file.Write("data"u8);
        file.Write(end * 4);
        file.Write(MemoryMarshal.AsBytes(samples.AsSpan(0, end * 2)));
    }
}
