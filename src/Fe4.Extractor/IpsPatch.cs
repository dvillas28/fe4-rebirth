using System.Buffers.Binary;

namespace Fe4.Extractor;

/// <summary>IPS as used by the two Project Naga patches, which both expand the cartridge image.</summary>
public sealed class IpsPatch
{
    private readonly byte[] _patch;
    private readonly int _length;

    public IpsPatch(byte[] patch)
    {
        _patch = patch;
        // Validate before allocating. The last byte written tells us whether the offsets include the copier header.
        _length = ReadRecords([]);
    }

    public Rom Apply(Rom original)
    {
        var header = Rom.HeaderSize(_length);
        var image = new byte[Math.Max(_length, original.Data.Length + header)];
        original.Data.CopyTo(image.AsSpan(header));
        ReadRecords(image);
        return new Rom(image);
    }

    private int ReadRecords(Span<byte> image)
    {
        ReadOnlySpan<byte> input = _patch;
        if (!Take(ref input, 5).SequenceEqual("PATCH"u8))
        {
            throw InvalidPatch();
        }

        var length = 0;
        var remaining = Rom.MaxFileSize;
        while (true)
        {
            var address = Take(ref input, 3);
            if (address.SequenceEqual("EOF"u8))
            {
                return input.IsEmpty && length > 0 ? length : throw InvalidPatch();
            }

            var offset = address[0] << 16 | BinaryPrimitives.ReadUInt16BigEndian(address[1..]);
            var size = BinaryPrimitives.ReadUInt16BigEndian(Take(ref input, 2));
            var repeat = size == 0;
            if (repeat)
            {
                size = BinaryPrimitives.ReadUInt16BigEndian(Take(ref input, 2));
            }

            // Bound both the resulting file and the work of overlapping runs.
            if (size == 0 || size > remaining || offset + size > Rom.MaxFileSize)
            {
                throw InvalidPatch();
            }

            remaining -= size;
            length = Math.Max(length, offset + size);
            var data = Take(ref input, repeat ? 1 : size);
            if (!image.IsEmpty)
            {
                var destination = image.Slice(offset, size);
                if (repeat)
                {
                    destination.Fill(data[0]);
                }
                else
                {
                    data.CopyTo(destination);
                }
            }
        }
    }

    private static ReadOnlySpan<byte> Take(ref ReadOnlySpan<byte> input, int count)
    {
        if (input.Length < count)
        {
            throw InvalidPatch();
        }

        var data = input[..count];
        input = input[count..];
        return data;
    }

    private static RomException InvalidPatch() =>
        new("Invalid or damaged IPS patch. Extract a fresh .ips file from Project Naga beta 7 and try again.");
}
