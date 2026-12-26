using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Core.Rules.Ai;

var folder = args[0];
string Data(string name) => Path.Combine(folder, name + ".json");
var data = GameData.Load(folder);
var chapter = ChapterData.Load(Data("chapters/prologue"));
var map = MapData.Load(Path.Combine(folder, "maps", "prologue"));
var blood = HolyBloodData.Load(Data("holy-blood"));
var combat = CombatData.Load(Data("combat"));
var terrain = TerrainData.Load(Data("terrain"));
var plans = PlanData.Load(Data("chapters/prologue-plans"), chapter);
var setup = new BattleSetup(data, blood);
var events = new EventRunner(ChapterEvents.Load(Data("chapters/prologue-events"), chapter),
    chapter, setup, terrain, blood, data.Items);
var seed = File.ReadAllText(args[1]).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
var random = new RandomNumbers(new RandomState(seed[1..], seed[0]));
var runner = new BattleRunner(combat, terrain, blood, data.Items, random, events);
var ai = new ArmyAi(plans, combat, terrain, blood, random);
var state = runner.Begin(setup.Start(chapter, BattleMap.From(map))).State;
var names = new Dictionary<int, string>();
using var log = File.CreateText(args[2]);
var step = 0;
Record();
foreach (var command in args.Skip(3))
{
    Order order = command switch
    {
        "end" => new EndPhaseOrder(),
        _ => throw new ArgumentException($"Unknown order {command}. Use end."),
    };
    state = runner.Execute(state, order).State;
    while (state.ActiveArmy != ChapterData.PlayerArmy && state.Outcome == BattleOutcome.Undecided)
    {
        Order? next = null;
        while (next is null && ai.NextUnit(state) is not null)
        {
            next = ai.Decide(state);
        }

        state = runner.Execute(state, next ?? new EndPhaseOrder()).State;
    }

    step++;
    Record();
}

void Record()
{
    void Write(string unit, string field, int value) => log.WriteLine($"{step} {unit} {field} {value}");
    Write("game", "turn", state.Turn);
    Write("game", "army", state.ActiveArmy);
    var luck = random.State;
    Write("game", "position", luck.Position);
    for (var i = 0; i < luck.Table.Length; i++)
    {
        Write("game", $"rng-{i}", luck.Table[i]);
    }

    foreach (var unit in state.AllUnits)
    {
        var tile = unit.Position;
        names.TryAdd(unit.Id, $"{unit.Character.Id}@{tile.X},{tile.Y}");
        var name = names[unit.Id];
        Write(name, "x", tile.X);
        Write(name, "y", tile.Y);
        Write(name, "hp", unit.Hp);
        Write(name, "exp", unit.Experience);
        Write(name, "army", unit.Army);
        for (var i = 0; i < unit.Inventory.Length; i++)
        {
            Write(name, $"uses-{i}", unit.Inventory[i].UsesLeft ?? -1);
        }
    }
}
