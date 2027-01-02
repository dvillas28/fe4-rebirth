using Fe4.Game.Map;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>One of the two who talk: its face and its text.</summary>
public partial class DialogueSide : Control
{
    public const int FontSize = 30;

    /// <summary>How much room a line has.</summary>
    public const float TextWidth = 836;

    // So that the edge of the letters at the ends of a line is not cut.
    private const float EdgeRoom = 4;

    private const float LineHeight = 40;

    // Those of the original are taller, and take the lines a little closer to the edges.
    internal const float OriginalLineHeight = 45;
    private const int TicksToOpen = 8;

    // The original's faces come in 16 steps and go in 8.
    private const float FadeIn = 1f / 16;
    private const float FadeOut = 1f / 8;
    private const int CaretOn = 20;
    private const int CaretOff = 12;

    // How far the edge of the text is from the top of the pictures of the tails, in their pixels.
    private const int TailEdge = 8;

    // In the picture of a face, to the right of it.
    private static readonly Vector2I PortraitSheet = new(80, 64);
    private static readonly Rect2 Face = new(0, 0, 48, 64);
    private static readonly Rect2 MouthPlace = new(0, 32, 32, 16);

    private readonly DialogueScript _script = null!;
    private readonly DialogueBox _box = null!;
    private readonly string _folder = "";
    private readonly bool _isLeft;
    private readonly bool _isOverMap;
    private readonly TextLines _text = null!;
    private readonly Dictionary<int, Texture2D> _faces = [];
    private int? _face;
    private float _faceSeen;
    private int _opened;
    private int _waited;

    // Null outside of the screens of the game, where there is only the text.
    private WindowStyle? _style;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private DialogueSide()
    {
    }

    /// <param name="folder">With the pictures of the faces.</param>
    public DialogueSide(DialogueScript script, DialogueBox box, Font font, string folder, bool isLeft, bool isOverMap)
    {
        (_script, _box, _folder, _isLeft, _isOverMap) = (script, box, folder, isLeft, isOverMap);
        // One that is there from the start does not have to open.
        _opened = box.IsOpen ? TicksToOpen : 0;
        MouseFilter = MouseFilterEnum.Ignore;
        var lineHeight = LabelText.IsOriginal(font) ? OriginalLineHeight : LineHeight;
        _text = new TextLines(box, font, lineHeight)
        {
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = LabelText.FilterFor(font),
            Size = new Vector2(TextWidth + 2 * EdgeRoom, lineHeight * DialogueBox.LineCount),
            Position = (isOverMap, isLeft) switch
            {
                (true, true) => new Vector2(248, 68),
                (true, false) => new Vector2(208, 532),
                (false, true) => new Vector2(60, 10),
                (false, false) => new Vector2(60, 590),
            },
        };
        // In the same middle.
        _text.Position -= new Vector2(EdgeRoom, (lineHeight - LineHeight) * DialogueBox.LineCount / 2);
        AddChild(_text);
    }

    public override void _EnterTree()
    {
        _style = this.Style();
        Theme = _style?.ThemeOf(WindowLook.Dialogue, side: null);
    }

    /// <summary>
    /// How far down the first line stands and how far the next one is, so that no letter of the original is cut. In some windows each of
    /// their pixels is larger, and then the lines get closer to each other.
    /// </summary>
    internal static (float First, float Height) OriginalLines(Font font)
    {
        const float Room = OriginalLineHeight * DialogueBox.LineCount;
        const int Gaps = DialogueBox.LineCount - 1;
        var (up, down) = OriginalFont.ReachOf(font);
        var height = Math.Min(OriginalLineHeight, (Room - up - down) / Gaps);
        return (up + (Room - up - down - height * Gaps) / 2, height);
    }

    // On a screen of 1280 x 720.
    internal Rect2 Paperwork => (_isOverMap, _isLeft) switch
    {
        (true, true) => new Rect2(60, 24, 1040, 208),
        (true, false) => new Rect2(180, 488, 1040, 208),
        (false, true) => new Rect2(0, 0, 1280, 140),
        (false, false) => new Rect2(0, 580, 1280, 140),
    };

    internal Rect2 FacePlace => (_isOverMap, _isLeft) switch
    {
        (true, true) => new Rect2(76, 32, 144, 192),
        (true, false) => new Rect2(1060, 496, 144, 192),
        (false, true) => new Rect2(160, 260, 240, 320),
        (false, false) => new Rect2(800, 260, 240, 320),
    };

    public void Place(Vector2 origin)
    {
        Position = origin;
        _text.Visible = _opened == TicksToOpen;
        _text.QueueRedraw();
        QueueRedraw();
    }

    /// <summary>Lets one frame of the original pass.</summary>
    public void Tick()
    {
        _opened = Math.Clamp(_opened + (_box.IsOpen ? 1 : -1), 0, TicksToOpen);
        _waited = _script.IsWaiting && _script.Active == _box ? _waited + 1 : 0;
        if (_face == _box.Portrait)
        {
            _faceSeen = Math.Min(1, _faceSeen + FadeIn);
            return;
        }

        // The one before goes first.
        _faceSeen -= FadeOut;
        if (_face is null || _faceSeen <= 0)
        {
            (_face, _faceSeen) = (_box.Portrait, 0);
        }
    }

    public override void _Draw()
    {
        var paper = Paperwork;
        var open = (float)_opened / TicksToOpen;
        if (_opened > 0 && _style is not null)
        {
            var height = paper.Size.Y * open;
            DrawStyleBox(GetThemeStylebox("panel", WindowStyle.Window), new Rect2(paper.Position.X, paper.GetCenter().Y - height / 2, paper.Size.X, height));
        }

        if (!_isOverMap && _opened == TicksToOpen && _style is not null)
        {
            DrawTail(_style);
        }

        if (_face is { } face)
        {
            DrawFace(face);
        }

        if (_script.IsWaiting && _script.Active == _box && _style is not null)
        {
            var picture = _isOverMap ? _style.Next : _style.NextInConversation;
            var size = new Vector2(picture.GetHeight(), picture.GetHeight());
            var isSecond = _waited % (CaretOn + CaretOff) >= CaretOn;
            var place = new Rect2(_text.Position + _text.Size + (_isOverMap ? new Vector2(-48, -14) : new Vector2(4, -42)), size * PixelGrid.PixelSize);
            PixelGrid.Of(this, place).Draw(this, picture, new Rect2(isSecond ? size.X : 0, 0, size));
        }
    }

    // The script still has them when the game closes. See Main.
    public override void _ExitTree()
    {
        foreach (var face in _faces.Values)
        {
            face.Dispose();
        }
    }

    /// <summary>Points from the text to who says it.</summary>
    private void DrawTail(WindowStyle style)
    {
        var picture = _isLeft ? style.TailDown : style.TailUp;
        var size = picture.GetSize();
        // From the edge of the text, which goes on through it, in pixels of the picture. Their size depends on the game's window.
        var edge = _isLeft ? new Vector2(380, Paperwork.End.Y) : new Vector2(770, Paperwork.Position.Y);
        PixelGrid.Of(this, new Rect2(edge, size * PixelGrid.PixelSize)).Draw(this, picture, new Rect2(Vector2.Zero, size), new Vector2(0, -TailEdge));
    }

    private void DrawFace(int id)
    {
        var picture = PictureOf(id);
        var place = FacePlace;
        var scale = place.Size / Face.Size;
        // The pictures look to the left, so who is on the left goes the other way round.
        DrawSetTransform(_isLeft ? new Vector2(place.End.X, place.Position.Y) : place.Position, 0, _isLeft ? scale * new Vector2(-1, 1) : scale);
        var seen = new Color(1, 1, 1, _faceSeen);
        DrawTextureRectRegion(picture, new Rect2(Vector2.Zero, Face.Size), Face, seen);
        if (_box.Mouth > 0 && _faceSeen >= 1)
        {
            DrawTextureRectRegion(picture, MouthPlace, new Rect2(48, 16 + _box.Mouth * 16, MouthPlace.Size), seen);
        }

        DrawSetTransform(Vector2.Zero);
    }

    private Texture2D PictureOf(int id)
    {
        if (!_faces.TryGetValue(id, out var picture))
        {
            picture = PictureFile.Load(Path.Combine(_folder, $"{id}.png"), PortraitSheet);
            _faces.Add(id, picture);
        }

        return picture;
    }

    /// <summary>The three lines, which go up behind the edge of the text.</summary>
    private sealed partial class TextLines : Control
    {
        private readonly DialogueBox _box = null!;
        private readonly Font _font = null!;
        private readonly float _lineHeight;

        private TextLines()
        {
        }

        public TextLines(DialogueBox box, Font font, float lineHeight) => (_box, _font, _lineHeight) = (box, font, lineHeight);

        public override void _Draw()
        {
            var letters = new TextLetters(
                _font, FontSize, GetThemeColor("font_color", nameof(Label)), GetThemeColor("font_outline_color", nameof(Label)), GetThemeConstant("outline_size", nameof(Label)));
            var (y, height) = LabelText.IsOriginal(_font) ? OriginalLines(_font) : (letters.BaselineIn(_lineHeight), _lineHeight);
            y -= _box.Scrolled * height / DialogueBox.LineHeight;
            foreach (var line in _box.Lines)
            {
                letters.Draw(this, line, new Vector2(EdgeRoom, y));
                y += height;
            }
        }
    }
}
