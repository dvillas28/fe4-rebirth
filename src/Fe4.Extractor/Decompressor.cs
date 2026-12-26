namespace Fe4.Extractor;

/// <summary>Unpacks the game's own compression format.</summary>
/// <remarks>
/// A stream is a list of commands, each writing some bytes, until a command of $FE or more.
/// Besides copying from its output, it can reread part of itself: commands $F8-$FD jump back for
/// a number of bytes and then return. That count may run out halfway through a command.
/// </remarks>
public static class Decompressor
{
    /// <summary>Reads the stream at an address, which must unpack to exactly the given size.</summary>
    public static byte[] Decompress(Rom rom, int address, int size)
    {
        var data = DecompressUpTo(rom, address, size);
        return data.Length == size
            ? data
            : throw new RomException($"The compressed data at ${address:X6} unpacks to {data.Length} bytes instead of {size}.");
    }

    /// <summary>Reads the stream at an address, which can unpack to fewer bytes than the given size, but not to more.</summary>
    public static byte[] DecompressUpTo(Rom rom, int address, int size) => new PackedStream(rom, address, size).Unpack();

    private sealed class PackedStream(Rom rom, int address, int size)
    {
        // A stream stays in one half of each bank, and goes on in the same half of the next.
        private const int HalfBank = 0x8000;

        private readonly byte[] _output = new byte[size];
        private int _written;
        private int _position = (address >> 16) * HalfBank + address % HalfBank;
        private int _rereadLeft;
        private int _returnPosition;

        public byte[] Unpack()
        {
            var rereads = 0;
            while (true)
            {
                int command = Read();
                switch (command)
                {
                    case < 0x40:
                        CopyInput((command & 0x3F) + 1);
                        break;
                    case < 0x50:
                        FillNibbles((command & 0x0F) + 2);
                        break;
                    case < 0x60:
                        Double((command & 0x0F) + 1);
                        break;
                    case < 0x70:
                        Interleave((command & 0x0F) + 2, fixedFirst: true);
                        break;
                    case < 0x80:
                        Interleave((command & 0x0F) + 2, fixedFirst: false);
                        break;
                    case < 0xC0:
                        CopyOutput(((command & 0x3C) >> 2) + 2, (command & 0x03) << 8 | Read());
                        break;
                    case < 0xE0:
                        var middle = Read();
                        CopyOutput(((command & 0x1F) << 1 | middle >> 7) + 2, (middle & 0x7F) << 8 | Read());
                        break;
                    case < 0xF0:
                        Repeat(((command & 0x0F) << 8 | Read()) + 3);
                        break;
                    case < 0xF8:
                        Repeat((command & 0x07) + 3);
                        break;
                    case < 0xFE:
                        // Rereads that only lead to other rereads would never end.
                        if (++rereads > size)
                        {
                            throw Damaged("never ends");
                        }

                        Reread(command);
                        break;
                    default:
                        return _output[.._written];
                }
            }
        }

        private void CopyInput(int count)
        {
            for (var i = 0; i < count; i++)
            {
                Write(Read());
            }
        }

        /// <summary>Writes bytes that share one nibble, with the other one packed two to a byte.</summary>
        private void FillNibbles(int count)
        {
            int header = Read();
            var isLowFixed = header >= 0x10;
            var shared = header & 0x0F;
            if (header >= 0x80)
            {
                // The header holds the first byte's own nibble, and the shared one is 0 or F.
                isLowFixed = (header & 0x10) != 0;
                shared = (header & 0x40) != 0 ? 0x0F : 0;
                WriteNibble(header & 0x0F);
            }

            var pair = 0;
            for (var i = 0; i < count; i++)
            {
                var isFirstOfPair = i % 2 == 0;
                pair = isFirstOfPair ? Read() : pair;
                WriteNibble(isFirstOfPair ? pair >> 4 : pair & 0x0F);
            }

            void WriteNibble(int nibble) =>
                Write((byte)(isLowFixed ? nibble << 4 | shared : shared << 4 | nibble));
        }

        private void Double(int count)
        {
            for (var i = 0; i < count; i++)
            {
                var value = Read();
                Write(value);
                Write(value);
            }
        }

        private void Interleave(int count, bool fixedFirst)
        {
            var fixedValue = Read();
            for (var i = 0; i < count; i++)
            {
                var value = Read();
                Write(fixedFirst ? fixedValue : value);
                Write(fixedFirst ? value : fixedValue);
            }
        }

        private void Repeat(int count)
        {
            var value = Read();
            for (var i = 0; i < count; i++)
            {
                Write(value);
            }
        }

        private void CopyOutput(int count, int distance)
        {
            if (distance == 0 || distance > _written)
            {
                throw Damaged($"copies from {distance} bytes back after writing {_written}");
            }

            // One by one: the copy may overlap what it writes.
            for (var i = 0; i < count; i++)
            {
                Write(_output[_written - distance]);
            }
        }

        private void Reread(int command)
        {
            // These bytes do not count towards a reread in progress, which this one replaces.
            int first = ReadUncounted();
            int count;
            int distance;
            if (command < 0xFC)
            {
                count = (command & 0x03) << 3 | first >> 5;
                distance = ((first & 0x1F) << 8 | ReadUncounted()) + 3;
            }
            else
            {
                count = (command & 0x01) << 2 | first >> 6;
                distance = (first & 0x3F) + 2;
            }

            _returnPosition = _position;
            _position -= distance;
            _rereadLeft = count + 3;
        }

        private byte Read()
        {
            var value = ReadUncounted();
            if (_rereadLeft > 0 && --_rereadLeft == 0)
            {
                _position = _returnPosition;
            }

            return value;
        }

        private byte ReadUncounted()
        {
            var half = address & HalfBank;
            var value = rom.Byte(_position / HalfBank << 16 | half | _position % HalfBank);
            _position++;
            return value;
        }

        private void Write(byte value)
        {
            if (_written == size)
            {
                throw Damaged($"unpacks to more than {size} bytes");
            }

            _output[_written++] = value;
        }

        private RomException Damaged(string problem) => new($"The compressed data at ${address:X6} {problem}.");
    }
}
