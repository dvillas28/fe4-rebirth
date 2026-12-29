using Fe4.Core.Data;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Menus;

/// <summary>The emblem of the project, which has its name, with the effects that the original gives to its letters. <see cref="TitleStage"/> moves it.</summary>
public partial class TitleEmblem : Control
{
    // How dark its shadow is when it is still, apart from what the original adds while it moves away.
    private const float ShadowDarkness = 0.2f;

    // Only C# has the second one, and Godot also keeps the first. See _ExitTree.
    private readonly Texture2D _picture = GD.Load<Texture2D>("res://Menus/emblem.png");
    private readonly ImageTexture _white;

    private float _light;
    private float _whiteness;
    private Vector2? _shadow;
    private float _darkness;

    public TitleEmblem()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        _white = Silhouette(_picture);
    }

    /// <summary>How much of its light it has, from 0 to 1.</summary>
    internal float Light => _light;

    /// <summary>How much of it is white, from 0 to 1.</summary>
    internal float Whiteness => _whiteness;

    /// <summary>How far its shadow is, in units of the interface, or null if it has none yet.</summary>
    internal Vector2? Shadow => _shadow;

    // As in HealGlow, so that the collector of C# does not free them in another thread.
    public override void _ExitTree()
    {
        _white.Dispose();
        _picture.Dispose();
    }

    /// <param name="place">In units of the interface.</param>
    /// <param name="unit">How many of them each pixel of the original takes.</param>
    /// <param name="light">See <see cref="Light"/>.</param>
    /// <param name="whiteness">See <see cref="Whiteness"/>.</param>
    /// <param name="shadow">Null before it has one.</param>
    public void Show(Rect2 place, float unit, float light, float whiteness, TitleShadowStep? shadow)
    {
        (Position, Size) = (place.Position, place.Size);
        (_light, _whiteness) = (light, whiteness);
        _shadow = shadow is null ? null : new Vector2(shadow.X, shadow.Y) * unit;
        _darkness = shadow is null ? 0 : ShadowDarkness + (float)shadow.Level / WindowShade.Darkest;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var place = new Rect2(Vector2.Zero, Size);
        if (_shadow is { } distance)
        {
            DrawTextureRect(_picture, place with { Position = distance }, false, new Color(0, 0, 0, _darkness));
        }

        DrawTextureRect(_picture, place, false, new Color(_light, _light, _light));
        if (_whiteness > 0)
        {
            DrawTextureRect(_white, place, false, new Color(1, 1, 1, _whiteness));
        }
    }

    /// <summary>The same shape, all white.</summary>
    private static ImageTexture Silhouette(Texture2D picture)
    {
        using var image = picture.GetImage();
        image.ClearMipmaps();
        image.Convert(Image.Format.Rgba8);
        var pixels = image.GetData();
        for (var i = 0; i < pixels.Length; i++)
        {
            // All but the transparency, which is the last one of each four.
            if (i % 4 != 3)
            {
                pixels[i] = byte.MaxValue;
            }
        }

        using var white = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, pixels);
        white.GenerateMipmaps();
        return ImageTexture.CreateFromImage(white);
    }
}
