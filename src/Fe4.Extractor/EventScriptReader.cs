using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>
/// Reads the scripts of the events of a chapter. It leaves out the commands that only make the original wait for the
/// console, load graphics or draw the screen again. A command that the prologue does not use is an error.
/// </summary>
internal sealed class EventScriptReader(Rom rom, ChapterData chapter)
{
    private const int PrologueChapter = 0;
    private const int None = 0xFFFF;
    private const int StartingGroup = 0;
    private const int ArrivingGroup = 1;

    // More than what any script of the prologue has. A longer one would be a script that never ends.
    private const int MaxSteps = 256;

    private const int GuardAction = 0x06;
    private const int FightAction = 0x0B;

    private const int HideUnitRoutine = 0xB182D1;
    private const int LoadNumber = 0xA9;

    // The attacker goes first, and its strike hits and is critical. The meaning of one of the bits is not known.
    private const int CriticalStrike = 0x0F;

    private readonly PlayerItems _playerItems = new(rom);
    private readonly HashSet<int> _characters = [];

    /// <summary>Everyone that the scripts read so far mention, by their IDs.</summary>
    public IReadOnlyCollection<int> Characters => _characters;

    /// <param name="isOpening">
    /// Whether it is the script that opens the chapter, which shows the units that are already on the map.
    /// </param>
    public EventStep[] Read(int address, bool isOpening = false)
    {
        var steps = new List<EventStep>();
        int? chosen = null;
        for (var count = 0; count < MaxSteps; count++)
        {
            var command = rom.Byte(address);
            switch (command)
            {
                case 0xFF when rom.Word(address) == 0xFFFF:
                    return [.. steps];
                case 0x02:
                    address = InSameBank(address, address + 1);
                    continue;
                case 0x08 when rom.Byte(address + 1) == PrologueChapter && rom.Byte(address + 3) == 0x03:
                    // What follows is different from here on, so each branch goes to the end of the script.
                    steps.Add(new IfHappened(
                        rom.Byte(address + 2),
                        Read(InSameBank(address, address + 4), isOpening),
                        Read(address + 6, isOpening)));
                    return [.. steps];
                case 0x42 when rom.Byte(address + 3) == 0:
                    chosen = CharacterAt(address + 1);
                    address += 4;
                    continue;
                case 0x39 when chosen is { } character:
                    steps.Add(new PointAt(character));
                    address++;
                    continue;
                case 0x4A or 0x4D:
                    address++;
                    var (change, changeLength) = ReadChange(address, isOpening);
                    AddKnown(change);
                    address += changeLength;
                    continue;
                default:
                    var (step, length) = ReadStep(address, chosen, isOpening);
                    AddKnown(step);
                    address += length;
                    continue;
            }
        }

        throw new RomException($"The event that reaches ${address:X6} does not end.");

        void AddKnown(EventStep? step)
        {
            if (step is not null)
            {
                steps.Add(step);
            }
        }
    }

    /// <summary>Returns a step and how many bytes it takes. The step is null for what the game does not need.</summary>
    /// <param name="chosen">The character that the previous commands refer to.</param>
    private (EventStep? Step, int Length) ReadStep(int address, int? chosen, bool isOpening) => rom.Byte(address) switch
    {
        0x0C => (new Speak(rom.Pointer(address + 1)), 4),
        0x0D => (new ShowCastleName(rom.Pointer(address + 1), Color: rom.Byte(address + 4), Frames: rom.Byte(address + 5)), 6),
        0x0E => (new PlayMusic(rom.Byte(address + 1)), 2),
        0x11 => (new PlaySound(rom.Byte(address + 1)), 2),
        0x12 => (new PlaySound(rom.Word(address + 1)), 3),
        0x13 => (new ResumeMusic(), 1),
        0x14 => (
            new Speak(
                rom.Pointer(address + 1),
                Backdrop: new Backdrop(rom.Byte(address + 4), Exit: rom.Byte(address + 5), Fade: rom.Byte(address + 6))),
            7),
        0x22 => (ReadWalkAway(address, chosen), 9),
        0x23 => (
            ArrivalOf(
                address + 1,
                new ArrivalWalk(
                    rom.Byte(address + 4), rom.Byte(address + 5), Speed: rom.Byte(address + 6), Color: rom.Byte(address + 7)),
                isOpening),
            8),
        0x24 => (ReadArrival(address, isOpening), 11),
        0x27 => (
            new WalkAlong(
                CharacterAt(address + 1),
                rom.Byte(address + 3),
                rom.Byte(address + 4),
                Speed: rom.Byte(address + 5) is var speed and < 0x10 ? speed : throw Unknown(address),
                Color: rom.Byte(address + 6),
                ReadMoves(rom.Pointer(address + 7))),
            10),
        0x28 => (ArrivalOf(address + 1, walk: null, isOpening), 4),
        0x29 => (null, 1), // Waits for the graphics of a unit.
        0x2A => (new WaitForWalkers(), 1),
        0x2B => (new ResumeWalkers(), 1),
        0x34 => (new Pause(rom.Word(address + 1)), 3),
        0x3A => (new PlaceCamera(rom.Byte(address + 1), rom.Byte(address + 2)), 3),
        0x3B => (null, 2), // Draws the map again.
        0x3F => (new ScrollCameraAlong(ReadMoves(rom.Pointer(address + 1)), rom.Byte(address + 4)), 5),
        0x40 => (new ScrollCamera(rom.Byte(address + 1), rom.Byte(address + 2), rom.Byte(address + 3)), 4),
        0x45 => (ReadRoutine(rom.Pointer(address + 1)), 4),
        0x46 => (new FadeIn(rom.Byte(address + 1)), 2),
        0x47 => (new FadeOut(rom.Byte(address + 1)), 2),
        0x4B when rom.Byte(address + 1) == PrologueChapter => (new Remember(rom.Byte(address + 2)), 3),
        0x4C when rom.Byte(address + 1) == PrologueChapter => (new Forget(rom.Byte(address + 2)), 3),
        0xFD => (null, 1), // Lets the console draw.
        _ => throw Unknown(address),
    };

    /// <summary>Same as <see cref="ReadStep"/>, for the commands that the scripts share with the list of the chapter.</summary>
    private (EventStep? Step, int Length) ReadChange(int address, bool isOpening) => rom.Byte(address) switch
    {
        0x34 when rom.Byte(address + 1) == PrologueChapter => (new EndChapter(), 2),
        0x36 => (new RememberForever(rom.Byte(address + 1)), 2),
        0x49 => (null, 3), // Loads the graphics of a character.
        0x4A => (null, 2), // Loads the graphics of a group.
        0x4E when isOpening && rom.Byte(address + 1) == StartingGroup => (new ShowOtherUnits(), 2),
        0x4E when !isOpening && rom.Byte(address + 1) == ArrivingGroup => (new ArriveRestOfGroup(), 2),
        0x57 => (
            new GiveItem(
                rom.Word(address + 1) == None ? null : CharacterAt(address + 1),
                _playerItems.ItemOf(rom.Byte(address + 3)),
                rom.Byte(address + 3)),
            4),
        0x5C => (new ChangeMap(), 1),
        0x5F => ReadAction(address),
        0x61 => (new GoIntoCastle(CharacterAt(address + 1), rom.Byte(address + 3)), 4),
        0x62 => (new GiveCastle(rom.Byte(address + 1), rom.Byte(address + 2)), 3),
        // The original also tells a unit that leaves for the chapter from one that leaves for the game.
        0x65 or 0x66 => (new Leave(CharacterAt(address + 1)), 3),
        0x68 => (new WantToTalk(Known(rom.Byte(address + 1)), Known(rom.Byte(address + 2))), 3),
        0x6D => (new PayForCastles(), 1),
        0x78 => (null, 1), // Keeps the number of turns.
        _ => throw Unknown(address),
    };

    /// <summary>Finds a unit by its group and its place there, counted from 1.</summary>
    private EventStep ArrivalOf(int address, ArrivalWalk? walk, bool isOpening)
    {
        var place = rom.Word(address + 1) - 1;
        // The first units of the chapter are not in the group.
        var first = chapter.StartingUnits.TakeWhile(unit => unit.Ai is null).Count();
        return (rom.Byte(address), isOpening) switch
        {
            (StartingGroup, true) => new ShowUnit(first + place, walk),
            (ArrivingGroup, false) => new ArriveFromGroup(place, walk),
            var (group, _) => throw new RomException($"An event uses group {group} of units at ${address:X6} in an unknown way."),
        };
    }

    private EventStep ReadArrival(int address, bool isOpening)
    {
        var arrival = new Arrive(
            CharacterAt(address + 1),
            Army: rom.Byte(address + 3),
            FromX: rom.Byte(address + 4),
            FromY: rom.Byte(address + 5),
            X: rom.Byte(address + 6),
            Y: rom.Byte(address + 7),
            Speed: rom.Byte(address + 8),
            Color: rom.Byte(address + 9),
            IsLeader: (rom.Byte(address + 10) & 0x80) != 0,
            Ai: (rom.Byte(address + 10) & 0x7F) is var ai and > 0 ? ai : null);
        if (!isOpening)
        {
            return arrival;
        }

        var unit = Array.FindIndex(
            chapter.StartingUnits,
            unit => (unit.CharacterId, unit.Army, unit.X, unit.Y) == (arrival.CharacterId, arrival.Army, arrival.X, arrival.Y));
        return unit >= 0
            ? new ShowUnit(unit, new ArrivalWalk(arrival.FromX, arrival.FromY, arrival.Speed, arrival.Color))
            : throw new RomException($"The opening shows character {arrival.CharacterId} where it does not start.");
    }

    private WalkAway ReadWalkAway(int address, int? chosen)
    {
        // From where the unit is, and then it is not seen any more.
        const int FromUnitAndGone = 0x30;
        var speed = rom.Byte(address + 7);
        return rom.Word(address + 3) == None && (speed & 0xF0) == FromUnitAndGone && chosen == rom.Word(address + 1)
            ? new WalkAway(
                chosen.Value, rom.Byte(address + 5), rom.Byte(address + 6), Speed: speed & 0x0F, Color: rom.Byte(address + 8))
            : throw Unknown(address);
    }

    private (EventStep Step, int Length) ReadAction(int address)
    {
        var character = CharacterAt(address + 1);
        var tile = new Tile(rom.Byte(address + 3), rom.Byte(address + 4));
        switch (rom.Byte(address + 5))
        {
            case GuardAction when rom.Word(address + 6) == None:
                var castle = chapter.Locations.FirstOrDefault(
                    place => place.Kind == LocationKind.Castle && BattleState.EntranceOf(place) == tile);
                return castle is not null
                    ? (new GuardCastle(character, castle.Id), 8)
                    : throw new RomException($"An event guards a castle whose gate is ({tile.X}, {tile.Y}), but there is none.");
            case FightAction:
                return (ReadFight(InSameBank(address, address + 8), character, CharacterAt(address + 6), tile), 10);
            default:
                throw Unknown(address);
        }
    }

    private StageFight ReadFight(int address, int attacker, int target, Tile tile) =>
        rom.Word(address) == target
        && rom.Word(address + 4) == attacker
        && rom.Byte(address + 6) == 0
        && rom.Byte(address + 13) == CriticalStrike
        && rom.Word(address + 14) == None
            ? new StageFight(attacker, target, tile.X, tile.Y, rom.Pointer(address + 7), rom.Pointer(address + 10))
            : throw new RomException($"The fight at ${address:X6} goes in an unknown way.");

    private Leave ReadRoutine(int routine) => routine == HideUnitRoutine && rom.Byte(routine) == LoadNumber
        ? new Leave(CharacterAt(routine + 1))
        : throw new RomException($"An event runs the unknown routine ${routine:X6}.");

    private WalkMove[] ReadMoves(int address)
    {
        const int Repeated = 9;
        var moves = new List<WalkMove>();
        while (moves.Count < MaxSteps)
        {
            var command = rom.Byte(address);
            switch (command)
            {
                case 0x80:
                    return [.. moves];
                case >= 1 and <= 8:
                    moves.Add(new WalkMove(WalkAction.Left + (command - 1), 1));
                    address++;
                    break;
                case >= Repeated + 1 and <= Repeated + 8:
                    moves.Add(new WalkMove(WalkAction.Left + (command - Repeated - 1), rom.Byte(address + 1)));
                    address += 2;
                    break;
                case 0x12:
                    moves.Add(new WalkMove(WalkAction.Pause, rom.Byte(address + 1)));
                    address += 2;
                    break;
                case 0x81:
                    moves.Add(new WalkMove(WalkAction.Stop));
                    address++;
                    break;
                case 0x84:
                    moves.Add(new WalkMove(WalkAction.ChangeSpeed, rom.Byte(address + 1)));
                    address += 2;
                    break;
                case >= 0x85 and <= 0x88:
                    moves.Add(new WalkMove(WalkAction.FaceLeft + (command - 0x85)));
                    address++;
                    break;
                default:
                    throw new RomException($"A walk of the prologue has the unknown move ${command:X2} at ${address:X6}.");
            }
        }

        throw new RomException($"The walk that reaches ${address:X6} does not end.");
    }

    private int InSameBank(int address, int pointer) => (address & 0xFF0000) | rom.Word(pointer);

    private int CharacterAt(int address) => Known(rom.Word(address));

    private int Known(int character)
    {
        _characters.Add(character);
        return character;
    }

    private RomException Unknown(int address) => new(
        $"An event of the prologue has the unknown command ${rom.Byte(address):X2} at ${address:X6}, or uses it in an unknown way.");
}
