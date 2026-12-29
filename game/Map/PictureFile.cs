using Godot;

namespace Fe4.Game.Map;

/// <summary>Opens the extracted pictures.</summary>
public static class PictureFile
{
    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the file is not usable.</summary>
    public static ImageTexture Load(string path, Vector2I size)
    {
        using var picture = LoadImage(path, size);
        return ImageTexture.CreateFromImage(picture);
    }

    /// <summary>The same, to change it before showing it.</summary>
    public static Image LoadImage(string path, Vector2I size)
    {
        var picture = LoadImage(path);
        if (picture.GetSize() != size)
        {
            throw new InvalidDataException($"{path} measures {picture.GetSize()} instead of {size}.");
        }

        return picture;
    }

    /// <summary>The same for a picture that can have any size.</summary>
    public static Image LoadImage(string path)
    {
        var picture = new Image();
        if (picture.LoadPngFromBuffer(File.ReadAllBytes(path)) != Error.Ok)
        {
            throw new InvalidDataException($"{path} is not a valid picture.");
        }

        return picture;
    }
}
