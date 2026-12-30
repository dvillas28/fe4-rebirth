namespace Fe4.Extractor;

/// <summary>Only a finished extraction can replace the current installation.</summary>
public sealed class DataInstallation(string root)
{
    // Increment when existing installations need new or corrected extractor output.
    private const int FormatVersion = 13;
    private string Pointer => Path.Combine(root, $"current-v{FormatVersion}");

    public string? Current()
    {
        if (!File.Exists(Pointer) || !Guid.TryParseExact(File.ReadAllText(Pointer), "N", out var id))
        {
            return null;
        }

        var path = Path.Combine(root, id.ToString("N"));
        return Directory.Exists(path) ? path : null;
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
