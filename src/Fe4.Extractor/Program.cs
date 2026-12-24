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
    Console.WriteLine(
        $"{data.Characters.Count} characters, {data.Classes.Count} classes, {data.Items.Count} items "
        + $"and the {prologue.Data.Width}x{prologue.Data.Height} prologue map in {args[1]}");
    return 0;
}
catch (Exception error) when (error is RomException or IOException or InvalidDataException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
