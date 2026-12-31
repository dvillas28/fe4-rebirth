namespace Fe4.Extractor;

/// <summary>Unicode readings of the glyphs that Project Naga puts in the first page of the font of the dialogues.</summary>
/// <remarks><see cref="Names.EnglishLetters"/> has only those that the texts use, so that any other stops their reading.</remarks>
internal static class EnglishFont
{
    // They follow one another from the code of 'A'.
    private const string Glyphs =
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz.,?!'-\"·:;()0123456789$%&*+/“”=[♪]~ß¡¿" +
        "ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÑŒÒÓÔÕÖØÙÚÛÜÝŸàáâãäåæçèéêëìíîïñœòóôõöøùúûüýÿ";

    private const int Space = 0xBF;

    public static IEnumerable<(char Letter, int Code)> Letters =>
        Glyphs.Select((letter, index) => (letter, Names.FirstLetterCode + index)).Append((' ', Space));
}
