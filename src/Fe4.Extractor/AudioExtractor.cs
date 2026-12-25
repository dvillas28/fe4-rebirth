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
        _uploads.Clear();
        int play = Prepare();
        byte[] blocks = _uploads.ToArray();
        foreach (var (name, command) in new[] { ("map-cursor", 5), ("menu-cursor", 6), ("confirm", 8), ("cancel", 33), ("prologue", play) })
        {
            bool music = command == play;
            var pcm = new short[64000 * (music ? 64 : 3)];
            int status;
            try
            {
                status = Render(_state, _state.Length, blocks, blocks.Length, command, pcm, pcm.Length);
            }
            catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
            {
                throw new RomException("Missing or incompatible fe4spc library. Rebuild the extractor for Linux or Windows x64.");
            }

            if (status < 0 || music && (status & 2) == 0 || !pcm.Any(value => value != 0))
            {
                throw new RomException($"SPC command ${command:X2} failed ({status}). Check the ROM and fe4spc library.");
            }

            WaveWriter.Save(Path.Combine(folder, name + ".wav"), pcm, music);
        }
    }

    private int Local(int address) => Bank + rom.Word(address);

    private int Prepare()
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
        int script = Local(Local(Header + 4) + (0x11 - 1) * 2);
        if (rom.Word(script) != 0x2C04 || rom.Word(script + 4) != 0x4400
            || rom.Word(script + 6) != 0xCB || rom.Word(script + 8) != 0)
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
                1 => Decompressor.Decompress(rom, address, length),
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
