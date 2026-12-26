using System.Text;
using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads one script. Font pages change the encoding, not the current speaker.</summary>
/// <param name="onWorldMap">Whether the narrator says it, who can also change the map of the continent.</param>
public sealed class DialogueReader(Rom rom, bool english, bool onWorldMap = false)
{
    private static readonly Dictionary<int, char> English = Names.EnglishLetters.ToDictionary(pair => pair.Code, pair => pair.Letter);

    // Blanks of several widths, with which Naga centers the names of the castles in their box.
    private const int FirstMargin = 0xA6;
    private const int LastMargin = 0xAD;

    public DialogueCue[] Read(int address)
    {
        var position = address;
        var page = 0;
        var text = new StringBuilder();
        var cues = new List<DialogueCue>();

        int Next() => english ? rom.FileBytes(position++, 1)[0] : rom.Byte(position++);

        void Flush()
        {
            if (text.Length > 0)
            {
                cues.Add(new DialogueText(text.ToString()));
                text.Clear();
            }
        }

        RomException Unknown(string kind, int code) =>
            new($"Unknown {kind} ${code:X2} at ${position - 1:X6} in {(english ? "English" : "Japanese")} dialogue ${address:X6}. Check the script and font page {page}.");

        while (position - address < 0x2000)
        {
            var code = Next();
            if (code is >= 9 and <= 14)
            {
                page = code - 9;
                if (english && page != 0)
                {
                    throw Unknown("font", code);
                }
                continue;
            }

            if (english && code is >= FirstMargin and <= LastMargin && cues.Count == 0 && text.Length == 0)
            {
                continue;
            }

            if (code >= 0x10)
            {
                if (!english && page == 1 && code is (0x17 or 0x18))
                {
                    Flush();
                    cues.Add(new DialogueCommand(code == 0x17 ? DialogueAction.SpaceFourPixels : DialogueAction.SpaceOnePixel));
                    continue;
                }

                char? letter = english
                    ? English.TryGetValue(code, out var value) ? value : null
                    : DialogueFont.Japanese(page, code);
                text.Append(letter ?? throw Unknown("letter", code));
                continue;
            }

            Flush();
            if (code == 1)
            {
                return [.. cues];
            }

            cues.Add(code switch
            {
                0 => Next() switch
                {
                    0x1D => new DialoguePause(Next()),
                    0x29 => new DialogueCommand(DialogueAction.ScrollAll),
                    0x3D => new DialogueCommand(DialogueAction.OpenBox),
                    0x3E => new DialogueCommand(DialogueAction.CloseBox),
                    0x3F => new LoadPortrait(Next() | Next() << 8),
                    0x40 => new DialogueCommand(DialogueAction.UnloadPortrait),
                    var other when onWorldMap && MapCueReader.Reads(other) => MapCueReader.Read(other, Next, Unknown),
                    var other => throw Unknown("command", other),
                },
                2 => new DialogueCommand(DialogueAction.NewLine),
                3 => new DialogueCommand(DialogueAction.Clear),
                4 => new DialogueCommand(DialogueAction.Scroll),
                6 => new DialogueCommand(DialogueAction.SelectLeft),
                7 => new DialogueCommand(DialogueAction.SelectRight),
                8 => new DialogueCommand(DialogueAction.WaitForInput),
                _ => throw Unknown("control", code),
            });
        }

        throw new RomException($"Missing end of dialogue at ${address:X6}. Check the event pointer.");
    }
}
