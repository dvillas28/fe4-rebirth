using Fe4.Extractor;

if (args.Length is < 2 or > 3)
{
    Console.Error.WriteLine("Usage: Fe4.Extractor <japanese ROM> <output folder> [english ROM]");
    return 1;
}

try
{
    var japanese = SupportedRoms.OpenJapanese(args[0]);
    var english = args.Length == 3 ? SupportedRoms.OpenEnglish(args[2]) : null;
    var data = new TableExtractor(japanese, english).Extract();
    data.Save(args[1]);
    var prologue = new MapExtractor(japanese).Extract(chapter: 0);
    prologue.Save(Path.Combine(args[1], "maps", "prologue"));
    var chapters = new ChapterExtractor(japanese);
    var chapter = chapters.ExtractPrologue(prologue.Data, data.Characters);
    chapter.Save(Path.Combine(args[1], "chapters", "prologue.json"));
    var plans = new PlanExtractor(japanese, chapters).ExtractPrologue(chapter);
    plans.Save(Path.Combine(args[1], "chapters", "prologue-plans.json"));
    var events = new EventExtractor(japanese, chapters).ExtractPrologue(chapter, data);
    events.Save(Path.Combine(args[1], "chapters", "prologue-events.json"));
    var dialogue = new DialogueExtractor(japanese, english).ExtractPrologue(events);
    dialogue.Save(args[1]);
    var backdrops = new BackdropExtractor(japanese).Extract();
    backdrops.Save(Path.Combine(args[1], "backdrops"));
    var sprites = new MapSpriteExtractor(japanese).Extract();
    sprites.Save(Path.Combine(args[1], "map-sprites"));
    var terrain = new TerrainExtractor(japanese).Extract();
    terrain.Save(Path.Combine(args[1], "terrain.json"));
    var holyBlood = new HolyBloodExtractor(japanese, data.Items).Extract();
    holyBlood.Save(Path.Combine(args[1], "holy-blood.json"));
    var combat = new CombatExtractor(japanese, data).Extract();
    combat.Save(Path.Combine(args[1], "combat.json"));
    var castleSeats = new CastleSeatExtractor(japanese).Extract();
    castleSeats.Save(Path.Combine(args[1], "castle-seats.json"));
    new AudioExtractor(japanese).Save(Path.Combine(args[1], "audio"));
    Console.WriteLine(
        $"{data.Characters.Count} characters, {data.Classes.Count} classes, {data.Items.Count} items, "
        + $"the {prologue.Data.Width}x{prologue.Data.Height} prologue map with {chapter.StartingUnits.Length} units, {plans.Armies.Sum(army => army.Count)} plans and {events.Rules.Length} events, "
        + $"{dialogue.Data.Conversations.Count} conversations and {dialogue.Portraits.Count} portraits, {backdrops.Pictures.Length} backdrops, "
        + $"{sprites.Data.Sprites.Length} map sprites, {terrain.Terrains.Length} terrains, "
        + $"{holyBlood.Bloodlines.Length} holy bloodlines, the weaknesses of {combat.ClassWeaknesses.Length} classes "
        + $"and {castleSeats.FirstGeneration.Length + castleSeats.SecondGeneration.Length} castle seats in {args[1]}");
    return 0;
}
catch (Exception error) when (error is RomException or IOException or InvalidDataException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
