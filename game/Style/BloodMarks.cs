using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Style;

/// <summary>The crest of a bloodline, as the original's page of holy blood has it.</summary>
public partial class BloodCrest : PixelOrnament
{
    private const int Side = 16;

    private readonly HolyBloodline _bloodline;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private BloodCrest()
    {
    }

    /// <param name="bloodline">Any but Loptous, which has none.</param>
    public BloodCrest(HolyBloodline bloodline)
        : base(new Vector2I(Side, Side)) => _bloodline = bloodline;

    protected override IEnumerable<ImageTexture> Load(ScreenPictures pictures) =>
        [pictures.TextureOf("blood-crests", new Rect2I((int)_bloodline * Side, 0, Side, Side))];

    protected override void DrawOn(PixelGrid grid) => grid.Draw(this, Textures[0], new Rect2(0, 0, Side, Side));
}

/// <summary>
/// The wheel of the original's page of holy blood, with a glint on each bloodline that a unit has. It is only the disc, because around it
/// there are names in another spelling.
/// </summary>
public partial class BloodWheel : PixelOrnament
{
    /// <summary>In pixels of the original, as the rest.</summary>
    public const int Side = 98;

    // Where the disc is in the original's screen, and in its picture, which only starts at another line.
    private const int Left = 79;
    internal const int Top = 115;
    internal const int PictureTop = 31;
    private const float Radius = 48.5f;

    private const int GlintPictures = 4;
    private const int GlintSize = 8;
    private const int MajorGlintSize = 16;
    private const float TicksPerSecond = 60;

    private readonly IReadOnlyList<HolyBlood> _blood = [];
    private readonly List<(Vector2 Place, int Size, int Ticks, int Pause)> _glints = [];
    private double _time;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private BloodWheel()
    {
    }

    public BloodWheel(IReadOnlyList<HolyBlood> blood)
        : base(new Vector2I(Side, Side)) => _blood = blood;

    public override void _Process(double delta)
    {
        _time += delta * TicksPerSecond;
        if (_glints.Count > 0 && Visible)
        {
            QueueRedraw();
        }
    }

    protected override IEnumerable<ImageTexture> Load(ScreenPictures pictures)
    {
        _glints.Clear();
        List<ImageTexture> textures = [Disc(pictures)];
        foreach (var blood in _blood)
        {
            var mark = pictures.Bloodlines.First(mark => mark.Bloodline == blood.Bloodline);
            foreach (var glint in GlintsOf(mark, blood.IsMajor))
            {
                textures.Add(pictures.TextureOf(glint.Name));
                _glints.Add((new Vector2(glint.Place.X - Left, glint.Place.Y - Top), glint.Size, glint.Ticks, glint.Pause));
            }
        }

        return textures;
    }

    /// <summary>What shines on a bloodline, from back to front.</summary>
    internal static IEnumerable<(string Name, ScreenPoint Place, int Size, int Ticks, int Pause)> GlintsOf(BloodMark mark, bool isMajor)
    {
        if (isMajor && mark is { MajorGlint: { } place, MajorGlintTicks: { } ticks })
        {
            // It goes around the other one, whose place in it is black, and never pauses.
            yield return ("blood-glint-major", place, MajorGlintSize, ticks, ticks);
        }

        yield return (
            mark.Bloodline == HolyBloodline.Loptous ? "blood-glint-loptous" : "blood-glint", mark.Glint, GlintSize, mark.GlintTicks, mark.GlintPause);
    }

    protected override void DrawOn(PixelGrid grid)
    {
        grid.Draw(this, Textures[0], new Rect2(0, 0, Side, Side));
        for (var i = 0; i < _glints.Count; i++)
        {
            var (place, size, ticks, pause) = _glints[i];
            grid.Draw(this, Textures[i + 1], new Rect2(PictureAt((int)_time, ticks, pause) * size, 0, size, size), place);
        }
    }

    /// <summary>Which of the pictures of a glint is seen. As in the original, it starts with the second one, and the first one stays for the pause.</summary>
    internal static int PictureAt(int time, int ticks, int pause)
    {
        var at = time % (pause + (GlintPictures - 1) * ticks);
        return at < (GlintPictures - 1) * ticks ? 1 + at / ticks : 0;
    }

    private static ImageTexture Disc(ScreenPictures pictures)
    {
        using var disc = pictures.ImageOf("blood-wheel", new Rect2I(Left, PictureTop, Side, Side));
        for (var y = 0; y < Side; y++)
        {
            for (var x = 0; x < Side; x++)
            {
                if (new Vector2(x + 0.5f - Side / 2f, y + 0.5f - Side / 2f).Length() > Radius)
                {
                    disc.SetPixel(x, y, Colors.Transparent);
                }
            }
        }

        return ImageTexture.CreateFromImage(disc);
    }
}
