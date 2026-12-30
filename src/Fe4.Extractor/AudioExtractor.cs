using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Fe4.Extractor;

public sealed class AudioExtractor(Rom rom)
{
    private const int Header = 0xF77C00;
    private const int Bank = 0xF70000;

    // The songs of the title start by themselves once they are loaded: the driver looks here for the number of one, and in a list for its address.
    private const int StartWhenLoaded = 0xFFF8;
    private const int SongAddresses = 0xFF7E;
    // A command can only start the first songs of that list, so the others take the place of this one.
    private const int TitleSong = 5;
    private const int StartTitleSong = 0xC0 | TitleSong;
    private const int IntroSongSeconds = 85;
    // The history of Jugdral. It ends when the history does.
    internal const int HistorySong = 4;
    private const int HistorySongSeconds = 40;
    // The weapons of the crusaders go away, and the name of the game turns white.
    private const int TitleWeapons = 0x10005;
    private const int TitleName = 0x10013;
    // The instructions that play them.
    private static readonly (int Address, int Command)[] TitleSounds = [(0x9BFBB0, TitleWeapons), (0x9BFBB8, TitleName)];

    // Each letter of the narrator. The narration asks for the second sound of the texts, and this plays it.
    private const int NarrationText = 2;
    private static readonly int[] NarrationTextSounds = [0x8B9202, 0x9189F1];
    // Where the original looks for what the second sound does.
    private const int NarrationTextPlace = 0x9189D7;

    private readonly byte[] _state = new byte[0x10200];
    private readonly List<byte> _uploads = [];

    [DllImport("fe4spc", EntryPoint = "render", CallingConvention = CallingConvention.Cdecl)]
    private static extern int Render(byte[] state, int size, byte[] uploads, int length,
        int command, [Out] short[] samples, int count);

    public void Save(string folder)
    {
        CheckNarrationText();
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
            if (id == 0x5E)
            {
                // It sounds with what its song brings, and it is only heard with it.
                SaveClip(folder, "narration-text", NarrationText, blocks, 0, 0);
            }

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

        SaveTitle(folder);
        SaveHistory(folder);
    }

    public void SaveHistory(string folder)
    {
        _uploads.Clear();
        var play = Prepare(HistorySong);
        SaveClip(folder, "jugdral-history", play, _uploads.ToArray(), 0, 0, HistorySongSeconds);
    }

    /// <summary>Saves the two songs of the intro, the one of the title, which is the second from its third part on, and the sounds of the last scenes.</summary>
    public void SaveTitle(string folder)
    {
        foreach (var (id, name, period, introSeconds) in new[]
        {
            (1, "title-intro", 0, 0), (2, "title-intro-end", 1451904, 62), (3, "title", 1451904, 31)
        })
        {
            _uploads.Clear();
            PrepareTitle(id);
            var blocks = _uploads.ToArray();
            SaveClip(folder, name, StartTitleSong, blocks, period, introSeconds);
            if (id == 2)
            {
                foreach (var (address, command) in TitleSounds)
                {
                    CheckSound(address, command & 0xFFFF);
                }

                // These use what this song brings.
                SaveClip(folder, "title-weapons", TitleWeapons, blocks, 0, 0);
                SaveClip(folder, "title-name", TitleName, blocks, 0, 0);
            }
        }
    }

    /// <summary>Makes sure that the narrator has the sound that <see cref="Save"/> takes.</summary>
    public void CheckNarrationText()
    {
        foreach (var address in NarrationTextSounds)
        {
            CheckSound(address, NarrationText);
        }

        if (rom.Word(NarrationTextPlace) != (NarrationTextSounds[1] & 0xFFFF))
        {
            throw Invalid(NarrationTextPlace);
        }
    }

    private void CheckSound(int address, int command)
    {
        const byte loadA = 0xA9;
        if (rom.Byte(address) != loadA || rom.Word(address + 1) != command)
        {
            throw Invalid(address);
        }
    }

    private void PrepareTitle(int id)
    {
        PrepareDriver();
        int script = Local(Local(Header + 4) + (id - 1) * 2);
        if (rom.Word(script) != 0x2C00 || rom.Word(script + 4) != 0)
        {
            throw Invalid(script);
        }

        var song = 0;
        Upload(Local(script + 2), false, (destination, bytes) =>
        {
            if (destination == StartWhenLoaded)
            {
                // Without it nothing sounds until the command, so the first note is not lost.
                song = bytes[0];
                return null;
            }

            return destination == SongAddresses + 0x10 * 2 ? SongAddresses + TitleSong * 2 : destination;
        });
        if (song != (id == 1 ? TitleSong : 0x10))
        {
            throw Invalid(script);
        }
    }

    /// <param name="seconds">For a song that ends, more than what it lasts.</param>
    private void SaveClip(string folder, string name, int command, byte[] blocks, int period, int intro, int seconds = 0)
    {
        int frames = command switch
        {
            _ when seconds > 0 => seconds * 32000,
            0x1E or TitleWeapons or TitleName => 5 * 32000,
            0xC9 => 20 * 32000,
            StartTitleSong when period == 0 => IntroSongSeconds * 32000,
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
            throw new RomException("Missing or incompatible fe4spc library. It exists for Linux and Windows x64 and for Android arm64: build again for one of them.");
        }

        // A song that ends is no longer playing.
        if (status < 0 || (command is 0xCB or 0xC8 && seconds == 0 || command == StartTitleSong && period > 0) && (status & 2) == 0 || !pcm.Any(value => value != 0))
        {
            throw new RomException($"SPC command ${command:X2} failed ({status}). Check the ROM and fe4spc library.");
        }

        // The echo on the title fade, the last sounds of the intro, jingles, game over and the songs that end settles at +/-1 indefinitely.
        if (seconds > 0 || command is 0x1E or 0xC9 or TitleWeapons or TitleName or (>= 0x91 and <= 0x95) || command == StartTitleSong && period == 0)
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

    private void PrepareDriver()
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
    }

    private int Prepare(int id)
    {
        PrepareDriver();
        int script = Local(Local(Header + 4) + (id - 1) * 2);
        int play = id switch
        {
            HistorySong => 0xC8,
            <= 0x21 or 0x6D or 0x88 => 0xCB,
            0x72 => 0xC9,
            _ => 0xC8
        };
        if (rom.Word(script) != (id is <= 0x21 and not HistorySong ? 0x2C04 : 0x2C00) || rom.Word(script + 4) != 0x4400
            || rom.Word(script + 6) != play || rom.Word(script + 8) != 0)
        {
            throw Invalid(script);
        }

        Upload(Local(script + 2), false);
        return rom.Word(script + 6);
    }

    /// <param name="place">Where each block goes, or null to leave it out. By default, where the list says.</param>
    private void Upload(int list, bool indirect, Func<int, byte[], int?>? place = null)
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

            if (id == 0xB000)
            {
                // The game forgets what it had unpacked.
                continue;
            }

            if (id is 0x3C or 0x3D && !indirect)
            {
                Upload(Local(Local(Header + 8) + id * 2), true, place);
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
            var actual = place is null ? destination : place(destination, bytes.ToArray());
            if (actual is not { } start)
            {
                destination += length;
                continue;
            }

            _uploads.AddRange([(byte)start, (byte)(start >> 8), (byte)length, (byte)(length >> 8)]);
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
