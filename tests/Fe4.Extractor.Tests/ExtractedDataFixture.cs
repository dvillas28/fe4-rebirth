using Fe4.Core.Data;

namespace Fe4.Extractor.Tests;

/// <summary>Extracts from the ROMs in the repository's root, which each developer supplies.</summary>
public sealed class ExtractedDataFixture
{
    private readonly GameData? _data;

    public ExtractedDataFixture()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "FE4.slnx")))
        {
            root = root.Parent;
        }

        var roms = (root ?? throw new DirectoryNotFoundException("The repository's root was not found."))
            .EnumerateFiles()
            .Where(file => file.Extension.ToLowerInvariant() is ".smc" or ".sfc" or ".zip")
            .Select(file => Rom.Open(file.FullName))
            .ToList();
        var japanese = roms.Find(rom => rom.Sha1 == SupportedRoms.JapaneseSha1);
        var english = roms.Find(rom => rom.Sha1 == SupportedRoms.ProjectNagaSha1);
        if (japanese is not null && english is not null)
        {
            _data = new TableExtractor(japanese, english).Extract();
        }
    }

    public GameData Data
    {
        get
        {
            Assert.SkipWhen(_data is null, "Needs both ROMs in the repository's root.");
            return _data;
        }
    }
}
