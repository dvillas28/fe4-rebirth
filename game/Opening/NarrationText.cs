using System.Text;
using Fe4.Core.Data;

namespace Fe4.Game.Opening;

/// <summary>One of the texts of the narrator as it goes on, in a box of two lines. It does not know how it looks.</summary>
/// <remarks>Time goes in the original's frames.</remarks>
/// <param name="ticksPerLetter">How long each letter takes.</param>
/// <param name="showOnMap">Does what the text asks of the map. The text goes on meanwhile.</param>
public sealed class NarrationText(IReadOnlyList<DialogueCue> cues, int ticksPerLetter, Action<DialogueCue> showOnMap)
{
    public const int LineCount = 2;

    /// <summary>How many pixels a line takes.</summary>
    public const int LineHeight = 16;

    /// <summary>What stands for a gap of one pixel between two letters, which only the original's letters need.</summary>
    public const char OnePixel = '\u200A';

    /// <summary>The same for one of four pixels.</summary>
    public const char FourPixels = '\u2005';

    private const int ScrollSpeed = 2;

    // The original scrolls three lines to empty the box, and takes a moment before and after it.
    private const int EmptyingTicks = 3 * LineHeight / ScrollSpeed;
    private const int EmptyTicks = 2;
    private const int LineTicks = LineHeight / ScrollSpeed;

    // How long it takes to start, and to go on after a button.
    private const int StartTicks = 4;
    private const int ResumeTicks = 2;

    private readonly StringBuilder[] _lines = [new(), new()];
    private int _line;
    private int _next;
    private int _character;
    private int _pause = StartTicks;

    // Which lines have letters that Accept has just shown, which nobody has read.
    private readonly bool[] _isNew = new bool[LineCount];

    // What is left of the scroll, and whether it empties the box.
    private int _scroll;
    private bool _isEmptying;

    public IReadOnlyList<string> Lines => [.. _lines.Select(line => line.ToString())];

    /// <summary>How far up the lines are, in pixels.</summary>
    public int Scrolled { get; private set; }

    /// <summary>Whether it waits for the player to read.</summary>
    public bool IsWaiting { get; private set; }

    public bool IsOver { get; private set; }

    /// <summary>Whether a letter came in the last frame. As in the conversations, the spaces are heard too.</summary>
    public bool IsLetterHeard { get; private set; }

    /// <summary>
    /// Goes on if it was waiting. If not, it shows at once all that comes before the next wait, as the conversations do. If that does not fit in
    /// the box, it shows what fits, and the rest comes when it would have come without this, or at once if it is asked for again.
    /// </summary>
    public void Accept()
    {
        if (IsWaiting)
        {
            (IsWaiting, _pause) = (false, ResumeTicks);
            return;
        }

        Array.Clear(_isNew);
        var saved = _pause;
        while (!IsWaiting && !IsOver)
        {
            if (LosesNewLetters())
            {
                _pause = saved;
                return;
            }

            Step();
            saved += _pause;
        }

        _pause = 0;
    }

    /// <summary>Whether what comes next takes away a line that nobody has had time to read.</summary>
    private bool LosesNewLetters() => _scroll == 0 && _next < cues.Count && cues[_next] is DialogueCommand command && command.Action switch
    {
        DialogueAction.NewLine => _line == LineCount - 1 && _isNew[0],
        DialogueAction.Scroll or DialogueAction.Clear => _isNew.Contains(true),
        _ => false,
    };

    /// <summary>Lets one frame of the original pass.</summary>
    public void Tick()
    {
        IsLetterHeard = false;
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
    }

    /// <summary>Does the next thing, and sets how long it takes.</summary>
    private void Step()
    {
        _pause = 0;
        if (_scroll > 0)
        {
            Scroll();
            return;
        }

        if (_next == cues.Count)
        {
            IsOver = true;
            return;
        }

        switch (cues[_next])
        {
            case DialogueText text:
                _lines[_line].Append(text.Text[_character++]);
                _isNew[_line] = true;
                IsLetterHeard = true;
                _pause = ticksPerLetter;
                if (_character < text.Text.Length)
                {
                    return;
                }

                _character = 0;
                break;
            case DialoguePause pause:
                _pause = pause.Frames;
                break;
            case DialogueCommand command:
                Do(command.Action);
                break;
            case var cue:
                showOnMap(cue);
                break;
        }

        _next++;
    }

    private void Do(DialogueAction action)
    {
        switch (action)
        {
            case DialogueAction.NewLine when _line < LineCount - 1:
                _line++;
                _pause = LineTicks;
                break;
            case DialogueAction.NewLine:
                (_scroll, _isEmptying) = (LineTicks, false);
                break;
            case DialogueAction.Scroll:
                (_scroll, _isEmptying, _pause) = (EmptyingTicks, true, 1);
                break;
            case DialogueAction.Clear:
                Clear();
                break;
            case DialogueAction.WaitForInput:
                IsWaiting = true;
                break;
            case DialogueAction.SpaceOnePixel or DialogueAction.SpaceFourPixels:
                _lines[_line].Append(action == DialogueAction.SpaceOnePixel ? OnePixel : FourPixels);
                // It takes as long as a letter, and is heard as one.
                (IsLetterHeard, _pause) = (true, ticksPerLetter);
                break;
            default:
                throw new NotSupportedException($"A narration asks for {action}, which the game does not know.");
        }
    }

    private void Scroll()
    {
        _pause = 1;
        Scrolled += ScrollSpeed;
        if (--_scroll > 0)
        {
            return;
        }

        if (_isEmptying)
        {
            Clear();
            _pause += EmptyTicks;
            return;
        }

        Scrolled = 0;
        var first = _lines[0].Clear();
        (_lines[0], _lines[1]) = (_lines[1], first);
        (_isNew[0], _isNew[1]) = (_isNew[1], false);
    }

    private void Clear()
    {
        foreach (var line in _lines)
        {
            line.Clear();
        }

        Array.Clear(_isNew);
        (_line, Scrolled) = (0, 0);
    }
}
