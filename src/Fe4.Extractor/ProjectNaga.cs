namespace Fe4.Extractor;

/// <summary>The optional file can be chosen before the Japanese ROM, even on a phone with no file names.</summary>
public sealed class ProjectNaga
{
    private const string Retry = "Choose a Project Naga beta 7 .ips file extracted from the download, or the translated ROM.";
    private readonly Rom? _english;
    private readonly IpsPatch? _patch;

    private ProjectNaga(Rom english) => _english = english;
    private ProjectNaga(IpsPatch patch) => _patch = patch;

    public static ProjectNaga Open(string path)
    {
        // Keep opening ROM archives directly. Only the ROM inside has a size limit.
        if (Path.GetExtension(path).ToLowerInvariant() is ".zip" or ".smc" or ".sfc")
        {
            return new ProjectNaga(Checked(() => Rom.Open(path), path));
        }

        if (new FileInfo(path).Length > Rom.MaxFileSize)
        {
            throw new RomException($"This file is too large. {Retry}");
        }

        return Read(File.ReadAllBytes(path), path);
    }

    public static ProjectNaga Read(byte[] file, string name)
    {
        // A copier header can start with the signature of a patch or a ZIP.
        if (Rom.HeaderSize(file.Length) != 0 && new Rom(file) is { Sha1: SupportedRoms.ProjectNagaSha1 } english)
        {
            return new ProjectNaga(english);
        }

        return file.AsSpan().StartsWith("PATCH"u8) || Path.GetExtension(name).Equals(".ips", StringComparison.OrdinalIgnoreCase)
            ? new ProjectNaga(new IpsPatch(file))
            : new ProjectNaga(Checked(() => Rom.Read(file), name));
    }

    public Rom Resolve(Rom japanese) => _english ?? Checked(() => _patch!.Apply(japanese), "The patched image");

    private static Rom Checked(Func<Rom> read, string name)
    {
        try
        {
            return SupportedRoms.English(read(), name);
        }
        catch (RomException error)
        {
            throw new RomException($"{error.Message} {Retry}");
        }
    }
}
