using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads what happens in the prologue, and when.</summary>
public sealed class EventExtractor(Rom rom, ChapterExtractor chapters)
{
    private const int EventBank = 0x900000;
    private const int EndOfList = 0xFFFF;
    private const int Always = 0xFF;
    private const int Anything = 0xFFFF;
    private const int PrologueChapter = 0;

    private const int EventScripts = 0x8FE8BF;
    private const int EventScriptCount = 562;

    // Where the description of a chapter points to its other lists.
    private const int MapChangesField = 2;
    private const int TalksField = 6;
    private const int BytesPerMapChange = 7;
    private const int BytesPerTalk = 8;

    // More than what any list of the prologue has. A longer one would be a list that never ends.
    private const int MaxRules = 64;

    // Each group of rules ends with one of these, so that the original can skip what is left of it.
    private const int EndOfActions = 0x20;
    private const int EndOfPhase = 0x25;
    private const int EndOfChecks = 0x2E;
    private const int EndMark = 0x6666;

    private const int PhaseBegins = 0x21;
    private const int IfHappened = 0x29;
    private const int IfNotHappened = 0x2A;
    private const int RunScript = 0x30;

    /// <param name="chapter">The prologue.</param>
    public ChapterEvents ExtractPrologue(ChapterData chapter, GameData data)
    {
        var scripts = new EventScriptReader(rom, chapter);
        var description = chapters.PrologueDescription();
        var rules = ReadRules(chapters.PrologueMapEvents(), scripts);
        var events = new ChapterEvents(
            [
                .. chapters.PrologueLastingEvents().Select(number => new RememberForever(number)),
                .. scripts.Read(ScriptAddress(chapters.PrologueOpeningEvent()), isOpening: true),
            ],
            rules,
            ReadMapChanges(EventBank | rom.Word(description + MapChangesField)),
            ReadTalks(EventBank | rom.Word(description + TalksField)),
            new HomeLinesExtractor(rom).Extract(chapter, rules.SelectMany(rule => rule.Then), data.Characters));
        events.Validate(chapter);

        var unknown = scripts.Characters.Except(data.Characters.Select(character => character.Id)).ToList();
        return unknown.Count == 0
            ? events
            : throw new RomException($"The events of the prologue use character {unknown[0]}, which does not exist.");
    }

    private EventRule[] ReadRules(int address, EventScriptReader scripts)
    {
        var rules = new List<EventRule>();
        var isPastActions = false;
        while (rom.Word(address) != EndOfList)
        {
            if (rules.Count == MaxRules)
            {
                throw new RomException($"The list of events that reaches ${address:X6} does not end.");
            }

            switch (rom.Byte(address))
            {
                case EndOfActions:
                    SkipEnd(EndOfActions);
                    isPastActions = true;
                    break;
                case PhaseBegins:
                    var phase = ReadPhase(address);
                    address += 6;
                    var checks = ReadChecks();
                    // The original marks the event itself, instead of the condition.
                    var once = rom.Byte(address) == RunScript ? FlagAt(address + 1) : null;
                    rules.Add(new EventRule(phase, once, checks, ReadCommand(isInRule: once is not null)));
                    if (checks.Length > 0)
                    {
                        SkipEnd(EndOfChecks);
                    }

                    SkipEnd(EndOfPhase);
                    break;
                case IfHappened or IfNotHappened:
                    rules.Add(new EventRule(null, null, ReadChecks(), ReadCommand(isInRule: false)));
                    SkipEnd(EndOfChecks);
                    break;
                default:
                    if (isPastActions)
                    {
                        throw Unknown(address);
                    }

                    var (occurrence, length) = ReadAction(address);
                    var flag = FlagAt(address + 1);
                    address += length;
                    rules.Add(new EventRule(occurrence, flag, [], ReadCommand(isInRule: false)));
                    break;
            }
        }

        return [.. rules];

        void SkipEnd(int command)
        {
            if (rom.Byte(address) != command || rom.Word(address + 1) != EndMark)
            {
                throw new RomException($"The events of the prologue should end a group at ${address:X6}, but it goes on.");
            }

            address += 3;
        }

        EventCheck[] ReadChecks()
        {
            var checks = new List<EventCheck>();
            for (; rom.Byte(address) is var command and (IfHappened or IfNotHappened); address += 2)
            {
                checks.Add(new EventCheck(rom.Byte(address + 1), command == IfHappened));
            }

            return [.. checks];
        }

        // The rule already has the condition of the command if it is in the rule.
        EventStep[] ReadCommand(bool isInRule)
        {
            var (steps, flag, length) = ReadConsequence(address, scripts);
            address += length;
            return flag is { } once && !isInRule ? [new IfHappened(once, [], [new Remember(once), .. steps])] : steps;
        }
    }

    /// <summary>Returns what a command does, what keeps it from doing it again, and how many bytes it takes.</summary>
    private (EventStep[] Steps, int? Once, int Length) ReadConsequence(int address, EventScriptReader scripts) =>
        rom.Byte(address) switch
        {
            0x00 => ([], null, 1),
            0x27 => ([new Remember(rom.Byte(address + 1))], null, 2),
            0x28 => ([new Forget(rom.Byte(address + 1))], null, 2),
            RunScript => (scripts.Read(ScriptAddress(rom.Word(address + 2))), FlagAt(address + 1), 4),
            0x31 => (
                [new Speak(rom.Pointer(address + 2), rom.Byte(address + 5) == 0 ? FightMoment.Start : FightMoment.Death)],
                FlagAt(address + 1),
                6),
            0x32 => (
                [new Speak(rom.Pointer(address + 2), FightMoment.Before, Music: rom.Byte(address + 5))],
                FlagAt(address + 1),
                7),
            _ => throw Unknown(address),
        };

    private int? FlagAt(int address) => rom.Byte(address) is var flag && flag == Always ? null : flag;

    private PhaseBegan ReadPhase(int address)
    {
        // Only the start of a phase, not of the action of a group or a unit.
        if (rom.Byte(address + 3) != 0 || rom.Word(address + 4) != 0)
        {
            throw Unknown(address);
        }

        return new PhaseBegan(FlagAt(address + 1), FlagAt(address + 2));
    }

    /// <summary>Returns what a condition waits for and how many bytes it takes.</summary>
    private (Occurrence Occurrence, int Length) ReadAction(int address) => rom.Byte(address) switch
    {
        0x02 => (new CastleSeized(Value(address + 2), Value(address + 4)), 6),
        0x04 when Value(address + 6) is null => (new CharactersTalked(Value(address + 2), Value(address + 4)), 8),
        0x05 => (new HomeCastleEntered(Value(address + 2), Value(address + 4)), 6),
        0x0A => (new VillageVisited(Value(address + 2), Value(address + 4)), 6),
        0x0D => (new CharactersFought(Value(address + 2), Value(address + 4), Value(address + 6), Value(address + 8)), 10),
        0x0F => (new CharacterLost(Value(address + 2), Value(address + 4)), 6),
        0x1A => (new CharacterFell(Value(address + 2), Value(address + 4)), 6),
        _ => throw Unknown(address),
    };

    private int? Value(int address) => rom.Word(address) is var value && value == Anything ? null : value;

    private int ScriptAddress(int script) => script < EventScriptCount
        ? rom.Pointer(EventScripts + script * 3)
        : throw new RomException($"The prologue runs the unknown event {script}.");

    private MapChangeRule[] ReadMapChanges(int address)
    {
        var changes = new List<MapChangeRule>();
        for (; rom.Word(address) != EndOfList; address += BytesPerMapChange)
        {
            RequireRoom(changes.Count, address);
            var tiles = EventBank | rom.Word(address + 5);
            var (width, height) = (rom.Byte(tiles), rom.Byte(tiles + 1));
            var rows = Enumerable.Range(0, height)
                .Select(y => Enumerable.Range(0, width).Select(x => (int?)rom.Word(tiles + 2 + (y * width + x) * 2)).ToArray());
            changes.Add(new MapChangeRule(
                rom.Byte(address + 2), new TileChange(rom.Byte(address + 3), rom.Byte(address + 4), [.. rows])));
        }

        return [.. changes];
    }

    private TalkPair[] ReadTalks(int address)
    {
        var talks = new List<TalkPair>();
        for (; rom.Word(address) != EndOfList; address += BytesPerTalk)
        {
            RequireRoom(talks.Count, address);
            if (rom.Byte(address + 7) != 0)
            {
                throw new RomException($"The conversation at ${address:X6} costs money, which is not known in the prologue.");
            }

            talks.Add(new TalkPair(rom.Byte(address + 2), rom.Word(address + 3), rom.Word(address + 5)));
        }

        return [.. talks];
    }

    private void RequireRoom(int count, int address)
    {
        if (count == MaxRules || rom.Word(address) != PrologueChapter)
        {
            throw new RomException($"The list of the prologue that reaches ${address:X6} does not end, or is of another chapter.");
        }
    }

    private RomException Unknown(int address) => new(
        $"The events of the prologue have the unknown command ${rom.Byte(address):X2} at ${address:X6}, or use it in an unknown way.");
}
