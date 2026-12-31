using System.Text;

namespace Fe4.Extractor;

internal static class Names
{
    private const int EnglishNamesOffset = 0x505C00;
    private const int EnglishNameSize = 16;
    private const int EnglishNameCount = 63;
    private const int EndOfText = 0x01;
    private const string BasicLetters =
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz.,?!'-\"·:;()0123456789$%&*+/";

    /// <summary>The code of 'A', where the English font starts.</summary>
    public const int FirstLetterCode = 0x10;

    /// <summary>The letters of the English font that names use. Any other stops the extraction.</summary>
    public static readonly IReadOnlyList<(int Code, char Letter)> EnglishLetters =
    [
        .. BasicLetters.Select((letter, index) => (FirstLetterCode + index, letter)),
        (0x89, 'á'),
        (0x91, 'é'),
        (0x9E, 'ö'),
        (0xBF, ' '),
    ];

    private static readonly Dictionary<int, char> LettersByCode =
        EnglishLetters.ToDictionary(letter => letter.Code, letter => letter.Letter);

    internal static readonly Encoding ShiftJis = CodePagesEncodingProvider.Instance.GetEncoding(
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

    /// <summary>Project Naga's name for a playable character, which it keeps as text, or null for any other.</summary>
    public static string? English(Rom rom, int characterId)
    {
        if (characterId is < 1 or > EnglishNameCount)
        {
            return null;
        }

        var name = new StringBuilder();
        var offset = EnglishNamesOffset + (characterId - 1) * EnglishNameSize;
        foreach (var code in rom.FileBytes(offset, EnglishNameSize))
        {
            if (code == EndOfText)
            {
                return name.Length > 0
                    ? name.ToString()
                    : throw new RomException($"Empty English name of character {characterId} at 0x{offset:X}.");
            }

            // Codes 9 to 15 change the font.
            if (code is >= 9 and < FirstLetterCode)
            {
                continue;
            }

            if (!LettersByCode.TryGetValue(code, out var letter))
            {
                throw new RomException($"Unknown character ${code:X2} in the English name of character {characterId} at 0x{offset:X}.");
            }

            name.Append(letter);
        }

        throw new RomException($"Unterminated English name of character {characterId} at 0x{offset:X}.");
    }
}
