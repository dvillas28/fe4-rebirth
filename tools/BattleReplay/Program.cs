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
// The last scene only shows who goes into the castle, because the battle is over. The original also moves them.
var insideAtTheEnd = new Dictionary<int, int>();
Record();
foreach (var command in File.ReadLines(args[3]))
{
    try
    {
        Play(command);
    }
    catch (Exception error)
    {
        // The error may come from the phase of another army, so its trace says where to look.
        Console.Error.WriteLine($"Order {step + 1}, '{command}', failed in Core. "
            + $"If the order is not legal, correct ORDERS in tools/compare_battle_with_game.py. {error}");
        return 1;
    }

    step++;
    Record();
}

return 0;

void Play(string command)
{
    var parts = command.Split(' ');
    Tile At(int i) => new(int.Parse(parts[i]), int.Parse(parts[i + 1]));
    int Actor(int i) => state.UnitAt(At(i))?.Id
        ?? throw new ArgumentException($"There is no unit at ({At(i).X}, {At(i).Y}).");
    int Inside(int character) => state.UnitsInside.FirstOrDefault(unit => unit.Character.Id == character)?.Id
        ?? throw new ArgumentException($"Character {character} is not inside a castle.");
    Order order = parts switch
    {
        ["wait", _, _, _, _] or ["wait", _, _, _, _, _] => new WaitOrder(Actor(1), At(3)),
        ["attack", _, _, _, _, _, _, _] => new AttackOrder(Actor(1), At(3), int.Parse(parts[5]), Actor(6)),
        ["heal", _, _, _, _, _, _, _] => new HealOrder(Actor(1), At(3), int.Parse(parts[5]), Actor(6)),
        ["store", var character, var index] => new StoreItemOrder(Inside(int.Parse(character)), int.Parse(index)),
        ["seize", _, _, _, _] => new SeizeOrder(Actor(1), At(3)),
        ["talk", _, _, _, _, _, _] => new TalkOrder(Actor(1), At(3), Actor(5)),
        ["assault", _, _, _, _, _, _, _] => new AttackOrder(Actor(1), At(3), int.Parse(parts[5]), Actor(6), true),
        ["enter", _, _, _, _] => new EnterCastleOrder(Actor(1), At(3)),
        ["visit", _, _, _, _] => new VisitVillageOrder(Actor(1), At(3)),
        // The original walks to the second tile, equips there and undoes the move.
        ["equip" or "guard", _, _, _, _, var slot] => new EquipOrder(Actor(1), int.Parse(slot)),
        ["sortie", _, _, _, _] => new WaitOrder(Actor(1), At(3)),
        ["end"] => new EndPhaseOrder(),
        _ => throw new ArgumentException("The action or its arguments are not valid."),
    };
    var result = runner.Execute(state, order);
    if (parts is ["guard", ..])
    {
        // The original only guards after the weapon is chosen, from the place of the guard.
        result = runner.Execute(result.State, new GuardCastleOrder(Actor(1), At(3)));
    }

    state = result.State;
    if (state.Outcome != BattleOutcome.Undecided)
    {
        foreach (var enter in result.Events.OfType<SceneShown>().Select(shown => shown.Step).OfType<GoIntoCastle>())
        {
            insideAtTheEnd[enter.CharacterId] = enter.Castle;
        }
    }

    while (state.ActiveArmy != ChapterData.PlayerArmy && state.Outcome == BattleOutcome.Undecided)
    {
        Order? next = null;
        while (next is null && ai.NextUnit(state) is not null)
        {
            next = ai.Decide(state);
        }

        state = runner.Execute(state, next ?? new EndPhaseOrder()).State;
    }
}

void Record()
{
    void Write(string unit, string field, int value) => log.WriteLine($"{step} {unit} {field} {value}");
    Write("game", "turn", state.Turn);
    Write("game", "army", state.ActiveArmy);
    Write("game", "won", state.Outcome == BattleOutcome.Won ? 1 : 0);
    foreach (var castle in state.Locations.Where(place => place.Kind == LocationKind.Castle))
    {
        Write("game", $"owner-{castle.Id}", state.CastleOwners.GetValueOrDefault(castle.Id, 7));
    }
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
        if ((insideAtTheEnd.TryGetValue(unit.Character.Id, out var last) ? last : unit.InsideCastle) is int castle)
        {
            Write(name, "castle", castle);
        }
        else
        {
            Write(name, "x", tile.X);
            Write(name, "y", tile.Y);
        }
        Write(name, "hp", unit.Hp);
        Write(name, "exp", unit.Experience);
        Write(name, "army", unit.Army);
        if (unit.PersonalStats is { } stats)
        {
            Write(name, "level", unit.Level);
            Write(name, "gold", unit.Gold);
            Write(name, "max-hp", stats.Hp);
            Write(name, "strength", stats.Strength);
            Write(name, "magic", stats.Magic);
            Write(name, "skill", stats.Skill);
            Write(name, "speed", stats.Speed);
            Write(name, "defense", stats.Defense);
            Write(name, "resistance", stats.Resistance);
            Write(name, "luck", stats.Luck);
        }
        Write(name, "equipped", unit.EquippedSlot is int slot ? 0x80 >> slot : 0);
        for (var i = 0; i < unit.Inventory.Length; i++)
        {
            Write(name, $"item-{i}", unit.Inventory[i].Item.Id);
            Write(name, $"uses-{i}", unit.Inventory[i].UsesLeft ?? -1);
        }
    }
}
