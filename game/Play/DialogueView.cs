using Fe4.Core.Data;
using Fe4.Game.Map;
using Godot;

namespace Fe4.Game.Play;

/// <summary>
/// Shows a conversation: over the map, in two boxes with the faces of those who talk, or in front of a picture, with the text
/// above and below. As in the original, who starts on the left goes above and looks to the right.
/// </summary>
public partial class DialogueView : Control
{
    private const float Width = 1280;
    private const float Height = 720;

    private readonly DialogueScript _script = null!;
    private readonly Texture2D? _backdrop;
    private readonly BackdropPicture? _picture;
    private readonly DialogueSide[] _sides = [];
    private int _ticks;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private DialogueView()
    {
    }

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the pictures are not usable.</summary>
    /// <param name="font">With all the letters of the conversation.</param>
    /// <param name="dataFolder">Where the extractor left its files.</param>
    /// <param name="backdrop">The number of the picture behind, or null over the map.</param>
    public DialogueView(DialogueScript script, Font font, string dataFolder, BackdropData backdrops, int? backdrop)
    {
        _script = script;
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
        SetAnchorsPreset(LayoutPreset.FullRect);
        if (backdrop is { } number)
        {
            if (number >= backdrops.Pictures.Length)
            {
                throw new InvalidDataException($"The backdrop {number} is missing. Run the extractor again, as the README says.");
            }

            _picture = backdrops.Pictures[number];
            _backdrop = PictureFile.Load(
                BackdropData.PictureFile(Path.Combine(dataFolder, "backdrops"), number),
                new Vector2I(BackdropData.Width, BackdropData.Height * _picture.Frames));
        }

        var portraits = Path.Combine(dataFolder, "portraits");
        _sides =
        [
            new DialogueSide(script, script.Left, font, portraits, isLeft: true, isOverMap: _backdrop is null),
            new DialogueSide(script, script.Right, font, portraits, isLeft: false, isOverMap: _backdrop is null),
        ];
        foreach (var side in _sides)
        {
            AddChild(side);
        }
    }

    /// <summary>How far the map has darkened, from 0 to 1.</summary>
    private float Shade { get; set; }

    /// <summary>Lets one frame of the original pass.</summary>
    public void Tick()
    {
        // The original darkens the map in 5 steps of 2 frames.
        Shade = Math.Min(1, ++_ticks / 10f);
        _script.Tick();
        foreach (var side in _sides)
        {
            side.Tick();
        }
    }

    /// <summary>Draws it as it is now.</summary>
    public void Refresh()
    {
        // On a screen with another shape, the boxes over the map go to its edges, and the picture stays whole in the middle.
        var screen = GetViewportRect().Size;
        var left = (screen.X - Width) / 2;
        var top = _backdrop is null ? 0 : (screen.Y - Height) / 2;
        _sides[0].Place(new Vector2(left, top));
        _sides[1].Place(new Vector2(left, _backdrop is null ? screen.Y - Height : top));
        QueueRedraw();
    }

    public override void _Draw()
    {
        var screen = GetViewportRect().Size;
        if (_backdrop is null || _picture is null)
        {
            DrawRect(new Rect2(Vector2.Zero, screen), new Color(0, 0, 0, 0.35f * Shade));
            return;
        }

        var scale = Width / BackdropData.Width;
        var size = new Vector2(BackdropData.Width, BackdropData.Height);
        var frame = _ticks / _picture.TicksPerFrame % _picture.Frames;
        DrawRect(new Rect2(Vector2.Zero, screen), DialogueSide.Paper with { A = 1 });
        DrawTextureRectRegion(
            _backdrop,
            new Rect2(new Vector2((screen.X - Width) / 2, (screen.Y - size.Y * scale) / 2), size * scale),
            new Rect2(0, frame * size.Y, size));
    }

    // The script still has them when the game closes. See Main.
    public override void _ExitTree() => _backdrop?.Dispose();
}
