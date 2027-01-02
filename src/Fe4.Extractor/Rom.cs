using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Fe4.Extractor;

public sealed class RomException(string message) : Exception(message);

/// <summary>A cartridge image without its copier header, read by SNES address.</summary>
public sealed class Rom
{
    private const int CopierHeaderSize = 512;
    public const int MaxFileSize = 16 * 1024 * 1024;
    private static readonly string[] Extensions = [".smc", ".sfc"];

    private readonly byte[] _data;

    public Rom(byte[] image)
    {
        _data = HeaderSize(image.Length) == 0 ? image : image[CopierHeaderSize..];
        Sha1 = Convert.ToHexStringLower(SHA1.HashData(_data));
    }

    internal ReadOnlySpan<byte> Data => _data;

    internal static int HeaderSize(int length) => length % 1024 == CopierHeaderSize ? CopierHeaderSize : 0;

    public string Sha1 { get; }

    /// <summary>Opens a ROM file, or a ZIP that holds exactly one.</summary>
    public static Rom Open(string path)
    {
        if (!Path.GetExtension(path).Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return new Rom(File.ReadAllBytes(path));
        }

        using var file = File.OpenRead(path);
        return OnlyRomOf(file, path);
    }

    /// <summary>Reads what a ROM file has, or a ZIP that holds exactly one. For when there is no name to tell which it is.</summary>
    public static Rom Read(byte[] file)
    {
        if (!file.AsSpan().StartsWith("PK\x03\x04"u8))
        {
            return new Rom(file);
        }

        using var stream = new MemoryStream(file, writable: false);
        return OnlyRomOf(stream, "The ZIP");
    }

    private static Rom OnlyRomOf(Stream file, string name)
    {
        try
        {
            return OnlyRomIn(file, name);
        }
        catch (InvalidDataException)
        {
            throw new RomException($"{name} could not be opened. It is damaged, or it has a password or a compression that the game does not know. Copy it again, or choose the .smc or .sfc file.");
        }
    }

    private static Rom OnlyRomIn(Stream file, string name)
    {
        using var zip = new ZipArchive(file);
        var roms = zip.Entries
            .Where(entry => Extensions.Contains(Path.GetExtension(entry.Name).ToLowerInvariant()))
            .ToList();
        if (roms.Count != 1)
        {
            throw new RomException($"{name} must hold exactly one .smc or .sfc file, but holds {roms.Count}.");
        }

        if (roms[0].Length > MaxFileSize)
        {
            throw new RomException($"{roms[0].Name} is too large to be a SNES ROM.");
        }

        using var stream = roms[0].Open();
        using var image = new MemoryStream();
        stream.CopyTo(image);
        return new Rom(image.ToArray());
    }

    public byte Byte(int address) => Bytes(address, 1)[0];

    public int Word(int address) => BinaryPrimitives.ReadUInt16LittleEndian(Bytes(address, 2));

    /// <summary>Reads an address of three bytes.</summary>
    public int Pointer(int address) => Word(address) | Byte(address + 2) << 16;

    /// <summary>Reads by address in banks $C0-$FF, or their upper-half mirrors in $80-$BF. The English ROM also has $40-$7D.</summary>
    public ReadOnlySpan<byte> Bytes(int address, int length)
    {
        if (address is >= 0x400000 and < 0x7E0000)
        {
            return FileBytes(address, length);
        }

        var isMapped = address is >= 0xC00000 and <= 0xFFFFFF
            || (address is >= 0x800000 and < 0xC00000 && (address & 0x8000) != 0);
        if (!isMapped)
        {
            throw new RomException($"${address:X6} is not a ROM address.");
        }

        return FileBytes(address & 0x3FFFFF, length);
    }

    /// <summary>Reads by position in the file, for data beyond the original 4 MB.</summary>
    public ReadOnlySpan<byte> FileBytes(int offset, int length)
    {
        if (offset < 0 || offset + length > _data.Length)
        {
            throw new RomException($"Offset 0x{offset:X} is outside the ROM.");
        }

        return _data.AsSpan(offset, length);
    }
}
