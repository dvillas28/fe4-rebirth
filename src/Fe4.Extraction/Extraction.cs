namespace Fe4.Extractor;

public static class Extraction
{
    public static string Run(string japanesePath, string folder, string? englishPath, IProgress<int>? progress = null)
    {
        progress?.Report(0);
        var japanese = SupportedRoms.OpenJapanese(japanesePath);
        var english = englishPath is not null ? ProjectNaga.Open(englishPath).Resolve(japanese) : null;
        return Run(japanese, folder, english, progress);
    }

    /// <summary>The same with ROMs that are already open and are the supported ones.</summary>
    public static string Run(Rom japanese, string folder, Rom? english, IProgress<int>? progress = null)
    {
        progress?.Report(10);
        var data = new TableExtractor(japanese, english).Extract();
        data.Save(folder);
        var skills = new DescriptionExtractor(japanese, english).OfSkills();
        skills.Save(Path.Combine(folder, "skills.json"));
        progress?.Report(20);
        var prologue = new MapExtractor(japanese).Extract(chapter: 0);
        prologue.Save(Path.Combine(folder, "maps", "prologue"));
        progress?.Report(30);
        var chapters = new ChapterExtractor(japanese, english);
        var chapter = chapters.ExtractPrologue(prologue.Data, data.Characters);
        chapter.Save(Path.Combine(folder, "chapters", "prologue.json"));
        var plans = new PlanExtractor(japanese, chapters).ExtractPrologue(chapter);
        plans.Save(Path.Combine(folder, "chapters", "prologue-plans.json"));
        progress?.Report(40);
        var events = new EventExtractor(japanese, chapters).ExtractPrologue(chapter, data);
        events.Save(Path.Combine(folder, "chapters", "prologue-events.json"));
        progress?.Report(50);
        var dialogue = new DialogueExtractor(japanese, english).ExtractPrologue(events);
        dialogue.Save(folder);
        var narration = new NarrationExtractor(japanese, english).ExtractPrologue();
        narration.Save(folder);
        var worldMap = new WorldMapExtractor(japanese, english).Extract(narration.Data);
        worldMap.Save(Path.Combine(folder, "world-map"));
        var faces = new UnitPortraitExtractor(japanese).ExtractPrologue(chapter, events, data.Characters);
        faces.Save(Path.Combine(folder, "unit-portraits"));
        progress?.Report(60);
        var backdrops = new BackdropExtractor(japanese).Extract();
        backdrops.Save(Path.Combine(folder, "backdrops"));
        var windows = new WindowExtractor(japanese).Extract();
        windows.Save(Path.Combine(folder, "windows"));
        var icons = new IconExtractor(japanese).Extract();
        icons.Save(Path.Combine(folder, "icons"));
        var screens = new ScreenExtractor(japanese).Extract();
        screens.Save(Path.Combine(folder, "screens"));
        var title = new TitleExtractor(japanese, english).Extract();
        title.Save(Path.Combine(folder, "title"));
        var opening = new OpeningExtractor(japanese, english).Extract();
        opening.Save(Path.Combine(folder, "opening"));
        var letters = new LetterExtractor(japanese, english).Extract();
        letters.Save(Path.Combine(folder, "letters"));
        progress?.Report(70);
        var sprites = new MapSpriteExtractor(japanese).Extract();
        sprites.Save(Path.Combine(folder, "map-sprites"));
        progress?.Report(80);
        var terrain = new TerrainExtractor(japanese, english).Extract();
        terrain.Save(Path.Combine(folder, "terrain.json"));
        var holyBlood = new HolyBloodExtractor(japanese, data.Items).Extract();
        holyBlood.Save(Path.Combine(folder, "holy-blood.json"));
        var combat = new CombatExtractor(japanese, data).Extract();
        combat.Save(Path.Combine(folder, "combat.json"));
        var castleSeats = new CastleSeatExtractor(japanese).Extract();
        castleSeats.Save(Path.Combine(folder, "castle-seats.json"));
        progress?.Report(90);
        new AudioExtractor(japanese).Save(Path.Combine(folder, "audio"));
        return
            $"{data.Characters.Count} characters, {data.Classes.Count} classes, {data.Items.Count} items, {skills.Skills.Length} skill descriptions, "
            + $"the {prologue.Data.Width}x{prologue.Data.Height} prologue map with {chapter.StartingUnits.Length} units, {plans.Armies.Sum(army => army.Count)} plans and {events.Rules.Length} events, "
            + $"{dialogue.Data.Conversations.Count} conversations and {dialogue.Portraits.Count} portraits, a narration of {narration.Data.Steps.Length} steps and {narration.Portraits.Count} portraits, {worldMap.Pictures.Count} pictures of its map, {faces.Portraits.Count} portraits of units, {backdrops.Pictures.Length} backdrops, {windows.Pictures.Count} pictures of windows, {icons.Sheets.Count} sheets of icons, {screens.Pictures.Count} pictures of screens, {title.Pictures.Count} of the title and {opening.Pictures.Count} of the history and the card of the chapter, {letters.Data.Japanese.Letters.Length + (letters.Data.English?.Letters.Length ?? 0)} letters, "
            + $"{sprites.Data.Sprites.Length} map sprites, {terrain.Terrains.Length} terrains, "
            + $"{holyBlood.Bloodlines.Length} holy bloodlines, the weaknesses of {combat.ClassWeaknesses.Length} classes "
            + $"and {castleSeats.FirstGeneration.Length + castleSeats.SecondGeneration.Length} castle seats in {folder}";
    }
}
