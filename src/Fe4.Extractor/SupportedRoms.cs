namespace Fe4.Extractor;

/// <summary>The exact ROMs the extractor's addresses are valid for.</summary>
public static class SupportedRoms
{
    public const string JapaneseSha1 = "90f0bdeaf0151899f96281258fcb30899fbd0d44";
    public const string ProjectNagaSha1 = "2b6eb74646a527ba293b0e004db3e0134a28dc6c";

    public static Rom OpenJapanese(string path) => Japanese(Rom.Open(path), path);

    public static Rom OpenEnglish(string path) => English(Rom.Open(path), path);

    /// <summary>The same ROM, if it is the Japanese one.</summary>
    /// <param name="name">What the error calls the file.</param>
    public static Rom Japanese(Rom rom, string name) => Check(rom, name, JapaneseSha1, "the Japanese 1.0 ROM");

    /// <summary>The same ROM, if it is the English one.</summary>
    /// <param name="name">What the error calls the file.</param>
    public static Rom English(Rom rom, string name) => Check(rom, name, ProjectNagaSha1, "the supported Project Naga ROM");

    private static Rom Check(Rom rom, string name, string sha1, string description)
    {
        return rom.Sha1 == sha1
            ? rom
            : throw new RomException($"{name} is not {description}. Expected SHA-1 {sha1}, got {rom.Sha1}.");
    }
}
