using System.Text;

namespace Fe4.Extractor;

internal static class Names
{
    private const int EnglishNamesOffset = 0x505C00;
    private const int EnglishNameSize = 16;
    private const int EnglishNameCount = 63;
    private const int EndOfText = 0x01;
    private const int FirstGlyph = 0x10;
    private const string Glyphs =
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz.,?!'-\"·:;()0123456789$%&*+/";

    private static readonly Encoding ShiftJis = CodePagesEncodingProvider.Instance.GetEncoding(
        932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)!;

    /// <summary>Reads two-byte Shift-JIS characters up to a zero word.</summary>
    public static string Japanese(Rom rom, int address)
    {
        var length = 0;
        while (rom.Word(address + length) != 0)
        {
            length += 2;
        }

        return ShiftJis.GetString(rom.Bytes(address, length));
    }

    /// <summary>Project Naga's name for a playable character, or null for any other.</summary>
    public static string? English(Rom rom, int characterId)
    {
        if (characterId is < 1 or > EnglishNameCount)
        {
            return null;
        }

        var name = new StringBuilder();
        foreach (var code in rom.FileBytes(EnglishNamesOffset + (characterId - 1) * EnglishNameSize, EnglishNameSize))
        {
            if (code == EndOfText)
            {
                break;
            }

            // Codes 9 to 15 change the font.
            if (code is >= 9 and < FirstGlyph)
            {
                continue;
            }

            var glyph = code - FirstGlyph;
            if (glyph < 0 || glyph >= Glyphs.Length)
            {
                throw new RomException($"Unknown character ${code:X2} in the English name of character {characterId}.");
            }

            name.Append(Glyphs[glyph]);
        }

        return name.ToString();
    }
}
