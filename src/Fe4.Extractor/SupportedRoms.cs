namespace Fe4.Extractor;

/// <summary>The exact ROMs the extractor's addresses are valid for.</summary>
public static class SupportedRoms
{
    public const string JapaneseSha1 = "90f0bdeaf0151899f96281258fcb30899fbd0d44";
    public const string ProjectNagaSha1 = "2b6eb74646a527ba293b0e004db3e0134a28dc6c";

    public static Rom OpenJapanese(string path) => Open(path, JapaneseSha1, "the Japanese 1.0 ROM");

    public static Rom OpenEnglish(string path) => Open(path, ProjectNagaSha1, "the supported Project Naga ROM");

    private static Rom Open(string path, string sha1, string description)
    {
        var rom = Rom.Open(path);
        return rom.Sha1 == sha1
            ? rom
            : throw new RomException($"{path} is not {description}. Expected SHA-1 {sha1}, got {rom.Sha1}.");
    }
}
