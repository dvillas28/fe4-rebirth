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
    Console.WriteLine(
        $"{data.Characters.Count} characters, {data.Classes.Count} classes and {data.Items.Count} items in {args[1]}");
    return 0;
}
catch (Exception error) when (error is RomException or IOException or InvalidDataException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
