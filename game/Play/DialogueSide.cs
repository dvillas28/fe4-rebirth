using Fe4.Game.Map;
using Godot;

namespace Fe4.Game.Play;

/// <summary>One of the two who talk: its face and its text.</summary>
public partial class DialogueSide : Control
{
    public const int FontSize = 30;

    /// <summary>How much room a line has.</summary>
    public const float TextWidth = 836;

    private const float LineHeight = 40;
    private const int TicksToOpen = 8;

    // The original's faces come in 16 steps and go in 8.
    private const float FadeIn = 1f / 16;
    private const float FadeOut = 1f / 8;
    private const int CaretOn = 20;
    private const int CaretOff = 12;

    // In the picture of a face, to the right of it.
    private static readonly Vector2I PortraitSheet = new(80, 64);
    private static readonly Rect2 Face = new(0, 0, 48, 64);
    private static readonly Rect2 MouthPlace = new(0, 32, 32, 16);

    /// <summary>What is behind the text.</summary>
    public static readonly Color Paper = new(0.05f, 0.06f, 0.1f, 0.94f);

    private readonly DialogueScript _script = null!;
    private readonly DialogueBox _box = null!;
    private readonly string _folder = "";
    private readonly bool _isLeft;
    private readonly bool _isOverMap;
    private readonly TextLines _text = null!;
    private readonly StyleBoxFlat _paper = new() { BgColor = Paper };
    private readonly Dictionary<int, Texture2D> _faces = [];
    private int? _face;
    private float _faceSeen;
    private int _opened;
    private int _waited;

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
        _paper.SetCornerRadiusAll(isOverMap ? 6 : 0);
        _text = new TextLines(box, font)
        {
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
            Size = new Vector2(TextWidth, LineHeight * DialogueBox.LineCount),
            Position = (isOverMap, isLeft) switch
            {
                (true, true) => new Vector2(248, 68),
                (true, false) => new Vector2(208, 532),
                (false, true) => new Vector2(60, 10),
                (false, false) => new Vector2(60, 590),
            },
        };
        AddChild(_text);
    }

    // On a screen of 1280 x 720.
    private Rect2 Paperwork => (_isOverMap, _isLeft) switch
    {
        (true, true) => new Rect2(60, 24, 1040, 208),
        (true, false) => new Rect2(180, 488, 1040, 208),
        (false, true) => new Rect2(0, 0, 1280, 140),
        (false, false) => new Rect2(0, 580, 1280, 140),
    };

    private Rect2 FacePlace => (_isOverMap, _isLeft) switch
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
        if (_opened > 0)
        {
            var height = paper.Size.Y * open;
            DrawStyleBox(_paper, new Rect2(paper.Position.X, paper.GetCenter().Y - height / 2, paper.Size.X, height));
        }

        if (!_isOverMap && _opened == TicksToOpen)
        {
            DrawTail();
        }

        if (_face is { } face)
        {
            DrawFace(face);
        }

        if (_script.IsWaiting && _script.Active == _box && _waited % (CaretOn + CaretOff) < CaretOn)
        {
            var corner = _text.Position + new Vector2(_text.Size.X - 4, _text.Size.Y - 14);
            DrawColoredPolygon([corner, corner + new Vector2(22, 0), corner + new Vector2(11, 13)], Colors.White);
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
    private void DrawTail()
    {
        var (from, tip) = _isLeft ? (new Vector2(420, 140), new Vector2(380, 172)) : (new Vector2(780, 580), new Vector2(820, 548));
        var side = new Vector2(_isLeft ? 36 : -36, 0);
        DrawColoredPolygon([from, from + side, tip], Paper with { A = 1 });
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

        private TextLines()
        {
        }

        public TextLines(DialogueBox box, Font font) => (_box, _font) = (box, font);

        public override void _Draw()
        {
            var y = -_box.Scrolled * LineHeight / DialogueBox.LineHeight;
            // In the middle of the line.
            var baseline = (LineHeight - _font.GetHeight(FontSize)) / 2 + _font.GetAscent(FontSize);
            foreach (var line in _box.Lines)
            {
                if (line.Length > 0)
                {
                    DrawString(_font, new Vector2(0, y + baseline), line, fontSize: FontSize);
                }

                y += LineHeight;
            }
        }
    }
}
