using System.Runtime.InteropServices;

namespace Fe4.Extractor;

internal static class WaveWriter
{
    public static void Save(string path, short[] samples, int period, int intro)
    {
        bool loop = period > 0;
        // Match quiet crossings one measured period apart after the intro.
        int start = 0;
        int end = samples.Length / 2;
        if (loop)
        {
            int best = int.MaxValue;
            for (int i = Math.Max(1600, intro * 32000); i < (intro + 1) * 32000; i++)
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
        file.Write(36 + end * 4 + (loop ? 68 : 0));
        file.Write("WAVEfmt "u8);
        file.Write(16);
        file.Write((short)1);
        file.Write((short)2);
        file.Write(32000);
        file.Write(128000);
        file.Write((short)4);
        file.Write((short)16);
        if (loop)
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
