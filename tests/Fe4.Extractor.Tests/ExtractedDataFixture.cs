using System.IO.Compression;
using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Extractor.Tests;

/// <summary>Extracts from the ROMs in the repository's root, which each developer supplies.</summary>
public sealed class ExtractedDataFixture
{
    private readonly GameData? _data;
    private readonly Rom? _original;
    private readonly Rom? _translation;
    private readonly GameData? _japaneseData;
    private readonly MapExtractor? _maps;
    private readonly ExtractedMapSprites? _mapSprites;
    private readonly ChapterExtractor? _chapters;
    private readonly PlanExtractor? _plans;
    private readonly EventExtractor? _events;
    private readonly TerrainData? _terrain;
    private readonly HolyBloodData? _holyBlood;
    private readonly CombatData? _combat;
    private readonly CastleSeatData? _castleSeats;

    public Rom Original
    {
        get
        {
            Assert.SkipWhen(_original is null, "Missing Japanese ROM. See README.");
            return _original;
        }
    }

    public Rom Translation
    {
        get
        {
            Assert.SkipWhen(_translation is null, "Missing English ROM. See README.");
            return _translation;
        }
    }

    // The player may keep the Project Naga download alongside the ROMs.
    private static bool IsRomFile(FileInfo file)
    {
        if (!file.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return file.Extension.ToLowerInvariant() is ".smc" or ".sfc";
        }

        using var zip = ZipFile.OpenRead(file.FullName);
        return zip.Entries.Any(entry => Path.GetExtension(entry.Name).ToLowerInvariant() is ".smc" or ".sfc");
    }

    public ExtractedDataFixture()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "FE4.slnx")))
        {
            root = root.Parent;
        }

        var roms = (root ?? throw new DirectoryNotFoundException("The repository's root was not found."))
            .EnumerateFiles()
            .Where(IsRomFile)
            .Select(file => Rom.Open(file.FullName))
            .ToList();
        var japanese = roms.Find(rom => rom.Sha1 == SupportedRoms.JapaneseSha1);
        var english = roms.Find(rom => rom.Sha1 == SupportedRoms.ProjectNagaSha1);
        _original = japanese;
        _translation = english;
        if (japanese is not null && english is not null)
        {
            _data = new TableExtractor(japanese, english).Extract();
        }

        _japaneseData = japanese is null ? null : new TableExtractor(japanese).Extract();
        _maps = japanese is null ? null : new MapExtractor(japanese);
        _mapSprites = japanese is null ? null : new MapSpriteExtractor(japanese).Extract();
        _chapters = japanese is null ? null : new ChapterExtractor(japanese, english);
        _plans = japanese is null ? null : new PlanExtractor(japanese, _chapters!);
        _events = japanese is null ? null : new EventExtractor(japanese, _chapters!);
        _terrain = japanese is null ? null : new TerrainExtractor(japanese, english).Extract();
        _holyBlood = japanese is null ? null : new HolyBloodExtractor(japanese, _japaneseData!.Items).Extract();
        _combat = japanese is null ? null : new CombatExtractor(japanese, _japaneseData!).Extract();
        _castleSeats = japanese is null ? null : new CastleSeatExtractor(japanese).Extract();
    }

    public ExtractedDialogue PrologueDialogue(bool translated, ChapterEvents? events = null)
    {
        Assert.SkipWhen(_original is null || translated && _translation is null, "Missing ROMs. See README.");
        var data = translated ? Data : JapaneseData;
        var chapter = Chapters.ExtractPrologue(Maps.Extract(chapter: 0).Data, data.Characters);
        events ??= new EventExtractor(_original, Chapters).ExtractPrologue(chapter, data);
        return new DialogueExtractor(_original, translated ? _translation : null).ExtractPrologue(events);
    }

    public ExtractedNarration PrologueNarration(bool translated)
    {
        Assert.SkipWhen(_original is null || (translated && _translation is null), "Missing ROMs. See README.");
        return new NarrationExtractor(_original, translated ? _translation : null).ExtractPrologue();
    }

    public ExtractedWorldMap WorldMap(bool translated) =>
        new WorldMapExtractor(Original, translated ? _translation : null).Extract(PrologueNarration(translated).Data);

    public SkillDescriptions SkillDescriptions(bool translated)
    {
        Assert.SkipWhen(_original is null || (translated && _translation is null), "Missing ROMs. See README.");
        return new DescriptionExtractor(_original, translated ? _translation : null).OfSkills();
    }

    public ChapterData Prologue => Chapters.ExtractPrologue(Maps.Extract(chapter: 0).Data, Data.Characters);

    public PlanData ProloguePlans
    {
        get
        {
            Assert.SkipWhen(_plans is null, "Needs the Japanese ROM in the repository's root.");
            return _plans.ExtractPrologue(Prologue);
        }
    }

    public ChapterEvents PrologueEvents
    {
        get
        {
            Assert.SkipWhen(_events is null, "Needs the Japanese ROM in the repository's root.");
            return _events.ExtractPrologue(Prologue, Data);
        }
    }

    /// <summary>The prologue before its first turn.</summary>
    public BattleState PrologueStart =>
        new BattleSetup(Data, HolyBlood).Start(Prologue, BattleMap.From(Maps.Extract(chapter: 0).Data));

    public EventRunner PrologueEventRunner =>
        new(PrologueEvents, Prologue, new BattleSetup(Data, HolyBlood), Terrain, HolyBlood, Data.Items);

    /// <summary>The rules of the prologue, with its events.</summary>
    public BattleRunner PrologueRunner(IRandomNumbers luck) =>
        new(Combat, Terrain, HolyBlood, Data.Items, luck, PrologueEventRunner);

    public ChapterExtractor Chapters
    {
        get
        {
            Assert.SkipWhen(_chapters is null, "Needs the Japanese ROM in the repository's root.");
            return _chapters;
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

    /// <summary>What is extracted without the English ROM.</summary>
    public GameData JapaneseData
    {
        get
        {
            Assert.SkipWhen(_japaneseData is null, "Needs the Japanese ROM in the repository's root.");
            return _japaneseData;
        }
    }

    public MapExtractor Maps
    {
        get
        {
            Assert.SkipWhen(_maps is null, "Needs the Japanese ROM in the repository's root.");
            return _maps;
        }
    }

    public ExtractedMapSprites MapSprites
    {
        get
        {
            Assert.SkipWhen(_mapSprites is null, "Needs the Japanese ROM in the repository's root.");
            return _mapSprites;
        }
    }

    public TerrainData Terrain
    {
        get
        {
            Assert.SkipWhen(_terrain is null, "Needs the Japanese ROM in the repository's root.");
            return _terrain;
        }
    }

    public HolyBloodData HolyBlood
    {
        get
        {
            Assert.SkipWhen(_holyBlood is null, "Needs the Japanese ROM in the repository's root.");
            return _holyBlood;
        }
    }

    public CombatData Combat
    {
        get
        {
            Assert.SkipWhen(_combat is null, "Needs the Japanese ROM in the repository's root.");
            return _combat;
        }
    }

    public ExtractedBackdrops Backdrops => new BackdropExtractor(Original).Extract();

    public ExtractedWindows Windows => new WindowExtractor(Original).Extract();

    public ExtractedScreens Screens => new ScreenExtractor(Original).Extract();

    public ExtractedTitle Title(bool translated)
    {
        Assert.SkipWhen(_original is null || (translated && _translation is null), "Missing ROMs. See README.");
        return new TitleExtractor(_original, translated ? _translation : null).Extract();
    }

    public ExtractedOpening Opening(bool translated) => new OpeningExtractor(Original, translated ? Translation : null).Extract();

    public ExtractedIcons Icons => new IconExtractor(Original).Extract();

    /// <summary>The original with another value in one byte.</summary>
    public Rom Damaged(int address, byte value) => Damaged(Original, 0x400000, address, value);

    /// <summary>The same for the translation, whose data past the size of the original is in the same place of the file.</summary>
    public Rom DamagedTranslation(int address, byte value) => Damaged(Translation, 0x800000, address, value);

    private static Rom Damaged(Rom rom, int size, int address, byte value)
    {
        var image = rom.FileBytes(0, size).ToArray();
        image[address < 0x800000 ? address : address & 0x3FFFFF] = value;
        return new Rom(image);
    }

    public CastleSeatData CastleSeats
    {
        get
        {
            Assert.SkipWhen(_castleSeats is null, "Needs the Japanese ROM in the repository's root.");
            return _castleSeats;
        }
    }
}
