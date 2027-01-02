using Fe4.Extractor;

if (args.Length is < 2 or > 3)
{
    Console.Error.WriteLine("Usage: Fe4.Extractor <japanese ROM> <output folder> [Project Naga beta 7 .ips or English ROM]");
    return 1;
}

try
{
    Console.WriteLine(Extraction.Run(args[0], args[1], args.Length == 3 ? args[2] : null));
    return 0;
}
catch (Exception error) when (error is RomException or IOException or InvalidDataException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
