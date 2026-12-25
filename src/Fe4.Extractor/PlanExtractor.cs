using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <summary>Reads what each group of the prologue's armies wants to do.</summary>
public sealed class PlanExtractor(Rom rom, ChapterExtractor chapters)
{
    private const int EventBank = 0x900000;
    private const int EndOfGroups = 0xFFFF;
    private const int GroupsField = 7;
    private const int BytesPerPointer = 3;

    // No plan of the original is this long. More would be a plan that never ends.
    private const int MaxSteps = 64;

    private const int PrologueChapter = 0;
    private const int Talk = 12;
    private const int ModeCount = 9;

    /// <param name="chapter">The prologue.</param>
    public PlanData ExtractPrologue(ChapterData chapter)
    {
        var plans = new PlanData([.. chapters.PrologueArmyAddresses().Select(ReadArmy)]);
        plans.Validate(chapter);
        return plans;
    }

    private Dictionary<int, PlanStep[]> ReadArmy(int army)
    {
        var groups = new Dictionary<int, PlanStep[]>();
        var pointer = rom.Word(army + GroupsField);
        if (pointer == 0)
        {
            return groups;
        }

        for (var address = EventBank | pointer; rom.Word(address) != EndOfGroups; address += BytesPerPointer)
        {
            if (groups.Count == PlanData.GroupCount)
            {
                throw new RomException($"The army at ${army:X6} has more than {PlanData.GroupCount} groups.");
            }

            var plan = rom.Word(address) | rom.Byte(address + 2) << 16;
            groups.Add(groups.Count + 1, ReadPlan(plan, MaxSteps));
        }

        return groups;
    }

    private PlanStep[] ReadPlan(int address, int stepsLeft)
    {
        var steps = new List<PlanStep>();
        while (true)
        {
            var command = rom.Byte(address);
            if (command == 0xFF)
            {
                return [.. steps];
            }

            if (steps.Count >= stepsLeft)
            {
                throw new RomException($"The plan that reaches ${address:X6} does not end.");
            }

            var (step, length) = ReadStep(command, address, stepsLeft - steps.Count - 1);
            steps.Add(step);
            address += length;
        }
    }

    /// <summary>Returns a step and how many bytes it takes.</summary>
    private (PlanStep Step, int Length) ReadStep(int command, int address, int stepsLeft) => command switch
    {
        0x02 => (new SetMode(ReadMode(address + 1)), 2),
        0x06 => (new AttackCastle(rom.Byte(address + 1), ReadMode(address + 2)), 3),
        0x07 => (new DefendCastle(rom.Byte(address + 1), ReadMode(address + 2)), 3),
        0x0A => (new AttackOrHold(), 1),
        0x0E when rom.Byte(address + 3) == Talk => (new TalkTo(rom.Word(address + 1)), 4),
        0x17 => (new RaidVillages(), 1),
        0x18 => (new AttackFoes(), 1),
        0x1F => (new IfTurnReached(rom.Byte(address + 1), ReadBranch(address + 2, stepsLeft)), 4),
        0x20 when rom.Word(address + 1) == PrologueChapter =>
            (new IfEventHappened(rom.Byte(address + 3), ReadBranch(address + 4, stepsLeft)), 6),
        _ => throw new RomException($"The plan at ${address:X6} has the unknown command ${command:X2}, or uses it in an unknown way."),
    };

    private PlanStep[] ReadBranch(int address, int stepsLeft) => ReadPlan(EventBank | rom.Word(address), stepsLeft);

    private int ReadMode(int address)
    {
        var mode = rom.Byte(address);
        return mode < ModeCount
            ? mode
            : throw new RomException($"There is an unknown way to attack, {mode}, at ${address:X6}.");
    }
}
