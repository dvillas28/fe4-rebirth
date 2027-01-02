using System.Text;
using Fe4.Core.Data;

namespace Fe4.Game.Play;

/// <summary>What one of the two who talk has in its box.</summary>
public sealed class DialogueBox
{
    public const int LineCount = 3;

    /// <summary>How many pixels of the original a line takes.</summary>
    public const int LineHeight = 16;

    // The original changes the mouth every 8 frames while there is something to say.
    private const int TicksPerMouth = 8;
    private const int TicksToTalk = 15;
    private static readonly int[] Mouths = [0, 1, 2, 1, 0, 2, 1, 2];

    private readonly StringBuilder[] _lines = [new(), new(), new()];
    private int _line;
    private int _talk;
    private int _mouth;

    public bool IsOpen { get; internal set; }

    /// <summary>The number of the picture, or null if nobody is seen.</summary>
    public int? Portrait { get; internal set; }

    /// <summary>With the <see cref="LetterGaps"/> of the original.</summary>
    public IReadOnlyList<string> Lines => [.. _lines.Select(line => line.ToString())];

    /// <summary>How far up the lines are, in pixels of the original.</summary>
    public int Scrolled { get; private set; }

    /// <summary>Which of the three pictures of the mouth is seen. 0 is closed.</summary>
    public int Mouth => _talk >= TicksPerMouth ? Mouths[_mouth / TicksPerMouth % Mouths.Length] : 0;

    internal void Write(char character)
    {
        _lines[_line].Append(character);
        _talk = character == '･' ? _talk : TicksToTalk;
    }

    internal void WriteGap(char gap) => _lines[_line].Append(gap);

    /// <summary>Returns whether there is no room left, so the lines have to go up first.</summary>
    internal bool GoToNextLine()
    {
        if (_line == LineCount - 1)
        {
            return true;
        }

        _line++;
        return false;
    }

    /// <summary>Moves the lines up a little. Returns whether a line has just gone.</summary>
    internal bool ScrollBy(int pixels)
    {
        Scrolled += pixels;
        if (Scrolled < LineHeight)
        {
            return false;
        }

        Scrolled = 0;
        var first = _lines[0].Clear();
        (_lines[0], _lines[1], _lines[2]) = (_lines[1], _lines[2], first);
        return true;
    }

    internal void Clear()
    {
        foreach (var line in _lines)
        {
            line.Clear();
        }

        (_line, Scrolled) = (0, 0);
    }

    internal void Tick()
    {
        _talk = Math.Max(0, _talk - 1);
        _mouth = _talk > 0 ? _mouth + 1 : 0;
    }
}

/// <summary>What somebody said until the other one spoke.</summary>
/// <param name="Portrait">The number of its picture, or null if nobody was seen.</param>
public sealed record DialogueTurn(int? Portrait, bool IsLeft)
{
    private readonly List<StringBuilder> _lines = [];

    /// <summary>As the box had them, with the <see cref="LetterGaps"/> of the original. None is empty.</summary>
    public IEnumerable<string> Lines => _lines.Select(line => line.ToString()).Where(line => !string.IsNullOrWhiteSpace(line));

    internal void Write(char letter, bool isNewLine)
    {
        if (isNewLine)
        {
            _lines.Add(new StringBuilder());
        }

        _lines[^1].Append(letter);
    }
}

/// <summary>A conversation as it goes on. It does not know how it looks.</summary>
/// <remarks>Time goes in the original's frames, of which there are 60 in a second.</remarks>
public sealed class DialogueScript
{
    private const int TicksToOpen = 8;
    private const int ScrollSpeed = 2;

    // When a letter comes in each frame, the original only makes some of them sound.
    private const int TicksPerSound = 4;

    private readonly IReadOnlyList<DialogueCue> _cues;
    private readonly int _ticksPerCharacter;
    private readonly Queue<(DialogueBox Box, int Lines)> _scrolls = [];
    private DialogueBox _active;
    private int _next;
    private int _character;
    private int _scrolledLines;
    private bool _clearsAfterScroll;
    private int _pause;
    private int _ticks;
    private bool _hasWritten;
    private readonly List<DialogueTurn> _said = [];
    private bool _isNewLine = true;

    /// <param name="ticksPerCharacter">How long each letter takes.</param>
    /// <param name="present">Whose faces are there from the start, on each side, with their boxes open. Null if nobody's.</param>
    public DialogueScript(IReadOnlyList<DialogueCue> cues, int ticksPerCharacter, (int Left, int Right)? present = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ticksPerCharacter, 1);
        (_cues, _ticksPerCharacter) = (cues, ticksPerCharacter);
        // Some scripts do not say who starts, and it is always who is on the left.
        _active = Left;
        if (present is { } faces)
        {
            (Left.IsOpen, Left.Portrait) = (true, faces.Left);
            (Right.IsOpen, Right.Portrait) = (true, faces.Right);
        }
    }

    public DialogueBox Left { get; } = new();

    public DialogueBox Right { get; } = new();

    /// <summary>All that was said until now, also what the boxes no longer have. The last line may be half written, as in its box.</summary>
    public IReadOnlyList<DialogueTurn> Said => _said;

    /// <summary>Whether it waits for the player to read.</summary>
    public bool IsWaiting { get; private set; }

    public bool IsOver { get; private set; }

    /// <summary>Whether a letter that is heard came in the last frame. As in the original, the spaces are heard too.</summary>
    public bool IsLetterHeard { get; private set; }

    /// <summary>Whose turn it is.</summary>
    public DialogueBox Active => _active;

    /// <summary>Goes on if it was waiting. If not, it shows at once all that comes before the next wait.</summary>
    public void Accept()
    {
        if (IsWaiting)
        {
            IsWaiting = false;
            return;
        }

        while (!IsWaiting && !IsOver)
        {
            Step();
        }
    }

    public void Skip() => (IsWaiting, IsOver) = (false, true);

    /// <summary>Lets one frame of the original pass.</summary>
    public void Tick()
    {
        Left.Tick();
        Right.Tick();
        (_ticks, _hasWritten, IsLetterHeard) = (_ticks + 1, false, false);
        if (IsWaiting || IsOver)
        {
            return;
        }

        if (_pause > 0)
        {
            _pause--;
            return;
        }

        while (_pause == 0 && !IsWaiting && !IsOver)
        {
            Step();
        }

        // This frame is the first one.
        _pause = Math.Max(0, _pause - 1);
        IsLetterHeard = _hasWritten && (_ticksPerCharacter > 1 || _ticks % TicksPerSound == 0);
    }

    /// <summary>Does the next thing, and sets how long it takes.</summary>
    private void Step()
    {
        _pause = 0;
        if (_scrolls.TryPeek(out var scroll))
        {
            _pause = 1;
            if (scroll.Box.ScrollBy(ScrollSpeed) && ++_scrolledLines == scroll.Lines)
            {
                _scrolls.Dequeue();
                _scrolledLines = 0;
                if (_clearsAfterScroll)
                {
                    scroll.Box.Clear();
                }
            }

            return;
        }

        if (_next == _cues.Count)
        {
            IsOver = true;
            return;
        }

        switch (_cues[_next])
        {
            case DialogueText text:
                _active.Write(text.Text[_character]);
                Say(text.Text[_character++]);
                _hasWritten = true;
                _pause = _ticksPerCharacter;
                if (_character < text.Text.Length)
                {
                    return;
                }

                _character = 0;
                break;
            case DialoguePause pause:
                _pause = pause.Frames;
                break;
            case LoadPortrait portrait:
                _active.Portrait = portrait.Id;
                break;
            case DialogueCommand command:
                Do(command.Action);
                break;
            case var cue:
                throw new NotSupportedException($"A conversation has {cue.GetType().Name}, which the game does not know.");
        }

        _next++;
    }

    private void Say(char letter)
    {
        var isLeft = _active == Left;
        if (_said.Count == 0 || _said[^1].IsLeft != isLeft || _said[^1].Portrait != _active.Portrait)
        {
            _said.Add(new DialogueTurn(_active.Portrait, isLeft));
            _isNewLine = true;
        }

        _said[^1].Write(letter, _isNewLine);
        _isNewLine = false;
    }

    private void Do(DialogueAction action)
    {
        // Whatever is not a gap leaves the line, or has nothing to do with it when it comes before the first letter.
        _isNewLine |= action != DialogueAction.WaitForInput && LetterGaps.Of(action) is null;
        switch (action)
        {
            case DialogueAction.SelectLeft:
                _active = Left;
                break;
            case DialogueAction.SelectRight:
                _active = Right;
                break;
            case DialogueAction.OpenBox:
                _active.IsOpen = true;
                _pause = TicksToOpen;
                break;
            case DialogueAction.CloseBox:
                _active.Clear();
                _active.IsOpen = false;
                _pause = TicksToOpen;
                break;
            case DialogueAction.UnloadPortrait:
                _active.Portrait = null;
                break;
            case DialogueAction.NewLine:
                if (_active.GoToNextLine())
                {
                    Scroll(1, _active);
                }

                break;
            case DialogueAction.Clear:
                _active.Clear();
                break;
            case DialogueAction.Scroll:
                Scroll(DialogueBox.LineCount, _active);
                break;
            case DialogueAction.ScrollAll:
                // As in the original, first who talks and then the other.
                Scroll(DialogueBox.LineCount, _active, _active == Left ? Right : Left);
                break;
            case DialogueAction.WaitForInput:
                IsWaiting = true;
                break;
            default:
                if (LetterGaps.Of(action) is { } gap)
                {
                    _active.WriteGap(gap);
                    Say(gap);
                    break;
                }

                throw new NotSupportedException($"A conversation asks for {action}, which the game does not know.");
        }
    }

    private void Scroll(int lines, params ReadOnlySpan<DialogueBox> boxes)
    {
        _clearsAfterScroll = lines == DialogueBox.LineCount;
        foreach (var box in boxes)
        {
            _scrolls.Enqueue((box, lines));
        }
    }
}
