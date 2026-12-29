namespace Fe4.Extractor;

/// <summary>Only a finished extraction can replace the current installation.</summary>
public sealed class DataInstallation(string root)
{
    // Increment when existing installations need new or corrected extractor output.
    private const int FormatVersion = 10;
    private string Pointer => Path.Combine(root, $"current-v{FormatVersion}");

    /// <summary>Whether an extraction ended with this error because there was no space left.</summary>
    public static bool IsDiskFull(Exception error)
    {
        // The code of Linux and Android, and the one of Windows.
        const int noSpaceLeft = 28;
        const int errorDiskFull = unchecked((int)0x80070070);
        return error is IOException { HResult: noSpaceLeft or errorDiskFull };
    }

    public string? Current()
    {
        if (!File.Exists(Pointer) || !Guid.TryParseExact(File.ReadAllText(Pointer), "N", out var id))
        {
            return null;
        }

        var path = Path.Combine(root, id.ToString("N"));
        return Directory.Exists(path) ? path : null;
    }

    /// <summary>
    /// Deletes what the current installation does not use: extractions that never ended, because the system closed the game, and
    /// data of other versions. Only for when no other copy of the game can be using this folder.
    /// </summary>
    public void RemoveUnused()
    {
        if (!Directory.Exists(root))
        {
            return;
        }

        var current = Current();
        // The pointers go first, so that none is left without its data.
        foreach (var file in Directory.GetFiles(root).Where(file => current is null || file != Pointer))
        {
            File.Delete(file);
        }

        foreach (var folder in Directory.GetDirectories(root).Where(folder => folder != current))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    public string Install(Action<string> extract)
    {
        var id = Guid.NewGuid().ToString("N");
        var folder = Path.Combine(root, id);
        Directory.CreateDirectory(folder);
        var temporary = folder + ".tmp";
        try
        {
            extract(folder);
            File.WriteAllText(temporary, id);
            File.Move(temporary, Pointer, overwrite: true);
            return folder;
        }
        catch
        {
            try
            {
                File.Delete(temporary);
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                // A locked file must not hide the extraction error. Unpublished folders are ignored.
            }

            throw;
        }
    }
}
