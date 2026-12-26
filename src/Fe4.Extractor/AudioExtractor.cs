using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Fe4.Extractor;

public sealed class AudioExtractor(Rom rom)
{
    private const int Header = 0xF77C00;
    private const int Bank = 0xF70000;
    private readonly byte[] _state = new byte[0x10200];
    private readonly List<byte> _uploads = [];

    [DllImport("fe4spc", EntryPoint = "render", CallingConvention = CallingConvention.Cdecl)]
    private static extern int Render(byte[] state, int size, byte[] uploads, int length,
        int command, [Out] short[] samples, int count);

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        // Periods in stereo frames measured at the SPC pattern pointer ($24).
        foreach (var (id, name, period) in new[]
        {
            (0x11, "prologue", 1797552), (0x21, "verdane", 1509941),
            (0x1D, "allied", 990330), (0x20, "victory", 694684),
            (0x5E, "world-map", 2199128), (0x68, "talk", 725933),
            (0x6A, "death", 1398096), (0x6B, "chapter-intro", 1677984),
            (0x6C, "abduction", 507373), (0x73, "reinforcements", 590241),
            (0x74, "arvis", 1199147), (0x76, "ending", 1088899),
            (0x43, "precombat", 589824), (0x6D, "town-grannvale", 1438045),
            (0x88, "town-verdane", 699051), (0x72, "game-over", 0)
        })
        {
            _uploads.Clear();
            int play = Prepare(id);
            byte[] blocks = _uploads.ToArray();
            int introSeconds = id switch
            {
                0x6A => 46, // The first pass is 633 frames longer than later passes.
                0x20 or 0x76 => 10,
                _ => 6
            };
            SaveClip(folder, name, play, blocks, period, introSeconds);
            if (id == 0x11)
            {
                // One complete gait, starting after the first attack of the sample.
                foreach (var (movement, mode, frames) in new[]
                {
                    ("walk", 1, 8704), ("march", 2, 9728), ("ride", 3, 10752),
                    ("gallop", 4, 10752), ("flight", 5, 8704)
                })
                {
                    SaveClip(folder, movement, 0x1000 | mode, blocks, frames, 0);
                }

                SaveClip(folder, "minimap-scroll", 0x1B, blocks, 16896, 0);

                foreach (var (effect, command) in new[]
                {
                    ("text", 1), ("map-cursor", 5), ("menu-cursor", 6), ("menu-switch", 7), ("confirm", 8),
                    ("menu-open", 9), ("accept", 10), ("save-write", 0x0E),
                    ("status-down", 0x11), ("status-up", 0x12),
                    ("minimap-open", 0x19), ("minimap-close", 0x1D),
                    ("title-fade", 0x1E), ("title-flash", 0x84),
                    ("cancel", 0x21), ("invalid", 0x22),
                    ("exp-start", 11), ("exp-tick", 13), ("stat-gain", 35),
                    ("level-up", 0x91), ("obtained", 0x92), ("loss", 0x93),
                    ("village-gold", 0x94), ("castle-taken", 0x95),
                    // Interface effects use port 2 with a zero high byte.
                    ("unit-previous", 0x10026), ("unit-next", 0x10027), ("transaction", 0x10070),
                    ("hit", 0x1091), ("ranged", 0x1093), ("fatal", 0x1094),
                    ("no-damage", 0x1095), ("dodge", 0x1097), ("critical", 0x104E),
                    ("skill", 0x103D), ("cry-1", 0x1021), ("cry-2", 0x1022), ("cry-3", 0x1023),
                    ("raid", 0x1048), ("destroyed", 0x1049), ("fire-launch", 0x1051),
                    ("fire-impact", 0x104B), ("village-fire", 0x104C), ("heal", 0x1071), ("recover", 0x1073),
                    ("valflame-orb", 0x104D), ("valflame-impact", 0x1064),
                    // Event commands select port 2 with a zero high byte.
                    ("edain-event", 0x1006A), ("evans-event", 0x1006B),
                    ("sortie", 0x1001A), ("lovers", 0x1029),
                    ("siblings", 0x102D), ("crit-arrival", 0x102C)
                })
                {
                    SaveClip(folder, effect, command, blocks, 0, 0);
                }
            }
        }
    }

    private void SaveClip(string folder, string name, int command, byte[] blocks, int period, int intro)
    {
        int frames = command switch
        {
            0x1E => 5 * 32000,
            0xC9 => 20 * 32000,
            >= 0x91 and <= 0x95 => 8 * 32000,
            _ => period == 0 ? 96000 : period + (intro + 1) * 32000 + 2
        };
        var pcm = new short[frames * 2];
        int status;
        try
        {
            status = Render(_state, _state.Length, blocks, blocks.Length, command, pcm, pcm.Length);
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            throw new RomException("Missing or incompatible fe4spc library. Rebuild the extractor for Linux or Windows x64.");
        }

        if (status < 0 || command is 0xCB or 0xC8 && (status & 2) == 0 || !pcm.Any(value => value != 0))
        {
            throw new RomException($"SPC command ${command:X2} failed ({status}). Check the ROM and fe4spc library.");
        }

        // The echo on the title fade, jingles and game over settles at +/-1 indefinitely.
        if (command is 0x1E or 0xC9 or (>= 0x91 and <= 0x95))
        {
            int last = Array.FindLastIndex(pcm, sample => sample is < -1 or > 1);
            if (last < 0 || last >= pcm.Length - 32000)
            {
                throw new RomException($"Unexpected audio tail for ${command:X2}. Check the ROM and fe4spc library.");
            }

            Array.Resize(ref pcm, (last / 2 + 1) * 2);
        }

        WaveWriter.Save(Path.Combine(folder, name + ".wav"), pcm, period, intro);
    }

    private int Local(int address) => Bank + rom.Word(address);

    private int Prepare(int id)
    {
        "SNES-SPC700 Sound File Data"u8.CopyTo(_state);
        _state[0x2B] = 0xFF;
        int block = Bank + rom.Pointer(Header);
        for (int i = 0; i <= 5; i++)
        {
            int length = rom.Word(block);
            int target = rom.Word(block + 2);
            if (length == 0 && i == 5 && target == 0x200)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(_state.AsSpan(37), (ushort)target);
                break;
            }

            if (length == 0 || i == 5 || target + length > 65536)
            {
                throw Invalid(block);
            }

            rom.Bytes(block + 4, length).CopyTo(_state.AsSpan(256 + target));
            block += length + 4;
        }

        Upload(Local(Local(Header + 14)), false);
        int script = Local(Local(Header + 4) + (id - 1) * 2);
        int play = id switch
        {
            <= 0x21 or 0x6D or 0x88 => 0xCB,
            0x72 => 0xC9,
            _ => 0xC8
        };
        if (rom.Word(script) != (id <= 0x21 ? 0x2C04 : 0x2C00) || rom.Word(script + 4) != 0x4400
            || rom.Word(script + 6) != play || rom.Word(script + 8) != 0)
        {
            throw Invalid(script);
        }

        Upload(Local(script + 2), false);
        return rom.Word(script + 6);
    }

    private void Upload(int list, bool indirect)
    {
        int destination = 0;
        for (int p = list; p < list + 128; p += 2)
        {
            int id = rom.Word(p);
            if (id == 0)
            {
                if (!indirect)
                {
                    _uploads.AddRange([0, 0, 0, 0]);
                }

                return;
            }

            if (id == 0xC000)
            {
                p += 2;
                destination = rom.Word(p);
                continue;
            }

            if (id == 0x3C && !indirect)
            {
                Upload(Local(Local(Header + 8) + id * 2), true);
                continue;
            }

            if (id is < 100 or > 872)
            {
                throw Invalid(p);
            }

            int entry = Local(Header + 12) + (id - 100) * 8;
            int address = Bank + rom.Pointer(entry);
            int length = rom.Word(entry + 3);
            int target = rom.Word(entry + 5);
            destination = target == 0 ? destination : target;
            if (length == 0 || destination < 0x2380 || destination + length > 65536)
            {
                throw Invalid(entry);
            }

            ReadOnlySpan<byte> bytes = rom.Byte(entry + 7) switch
            {
                0 => rom.Bytes(address, length),
                1 or 3 => Decompressor.Decompress(rom, address, length),
                _ => throw Invalid(entry)
            };
            _uploads.AddRange([(byte)destination, (byte)(destination >> 8), (byte)length, (byte)(length >> 8)]);
            _uploads.AddRange(bytes);
            if ((length & 1) != 0)
            {
                _uploads.Add(rom.Byte(entry + 7) == 0 ? rom.Byte(address + length) : (byte)0);
            }

            destination += length;
        }

        throw Invalid(list);
    }

    private static RomException Invalid(int address) =>
        new($"Unexpected audio data at ${address:X6}. Check the Japanese 1.0 ROM.");
}
