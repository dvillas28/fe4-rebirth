using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Core.Rules.Ai;

namespace Fe4.Game.Play;

/// <summary>The battle being played, and the rules it is played with.</summary>
public sealed class BattleSession
{
    private readonly IReadOnlyList<CharacterData> _characters;
    private readonly TerrainData _terrain;
    private readonly HolyBloodData _holyBlood;
    private readonly BattleRunner _runner;
    private readonly ArmyAi _ai;

    private BattleSession(
        GameData data,
        CombatData combat,
        TerrainData terrain,
        HolyBloodData holyBlood,
        PlanData plans,
        CastleSeatData castleSeats,
        EventRunner events,
        BattleState start)
    {
        // The fights and the decisions of the enemies take their luck from the same place, as in the original.
        var random = RandomNumbers.AtPowerOn();
        (_characters, _terrain, _holyBlood, State) = (data.Characters, terrain, holyBlood, start);
        // The prologue is of the first generation.
        CastleSeats = castleSeats.FirstGeneration;
        Forecaster = new BattleForecaster(combat, terrain, holyBlood, data.Items);
        _runner = new BattleRunner(combat, terrain, holyBlood, data.Items, random, events);
        _ai = new ArmyAi(plans, combat, terrain, holyBlood, random);
    }

    public BattleState State { get; private set; }

    public BattleForecaster Forecaster { get; }

    /// <summary>Those of this generation. See <see cref="CastleSeatData.SeatOf"/>.</summary>
    public int[] CastleSeats { get; }

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <param name="name">The chapter's, which its files have.</param>
    public static BattleSession Load(string dataFolder, string name, ChapterData chapter, MapData map)
    {
        var data = GameData.Load(dataFolder);
        var holyBlood = HolyBloodData.Load(Path.Combine(dataFolder, "holy-blood.json"));
        var terrain = TerrainData.Load(Path.Combine(dataFolder, "terrain.json"));
        var setup = new BattleSetup(data, holyBlood);
        var events = ChapterEvents.Load(Path.Combine(dataFolder, "chapters", $"{name}-events.json"), chapter);
        return new BattleSession(
            data,
            CombatData.Load(Path.Combine(dataFolder, "combat.json")),
            terrain,
            holyBlood,
            PlanData.Load(Path.Combine(dataFolder, "chapters", $"{name}-plans.json"), chapter),
            CastleSeatData.Load(Path.Combine(dataFolder, "castle-seats.json")),
            new EventRunner(events, chapter, setup, terrain, holyBlood, data.Items),
            setup.Start(chapter, BattleMap.From(map)));
    }

    /// <summary>Goes on from another battle of the same chapter. For the tests.</summary>
    public void Restart(BattleState state) => State = state;

    /// <summary>Whether a unit has a staff with which it can heal now.</summary>
    public bool CanHeal(BattleUnit unit) => !Healing.StavesOf(unit, _holyBlood).IsEmpty;

    /// <summary>See <see cref="Healing.ChoicesInside"/>.</summary>
    public IReadOnlyList<HealChoice> HealsInside(BattleUnit unit) => Healing.ChoicesInside(State, unit, _holyBlood);

    public IReadOnlyList<BattleEvent> Begin() => Keep(_runner.Begin(State));

    public IReadOnlyList<BattleEvent> Execute(Order order) => Keep(_runner.Execute(State, order));

    /// <summary>
    /// Returns the next order of the army whose phase it is, if it is not the player's: the end of the phase when nobody has
    /// anything else to do.
    /// </summary>
    public Order NextOrder()
    {
        while (_ai.NextUnit(State) is not null)
        {
            if (_ai.Decide(State) is { } order)
            {
                return order;
            }
        }

        return new EndPhaseOrder();
    }

    /// <param name="goesOut">See <see cref="UnitChoices"/>.</param>
    public UnitChoices ChoicesOf(int unitId, bool goesOut) => new(State, unitId, _terrain, _holyBlood, Forecaster, goesOut);

    /// <summary>Returns the range of any unit, to look at.</summary>
    public MovementRange RangeOf(int unitId) => MovementRange.Of(State, unitId, _terrain, _holyBlood);

    /// <summary>Returns the battle as it would be if a unit were on another tile, out of any castle.</summary>
    public BattleState With(int unitId, Tile tile) =>
        State.With(State.Unit(unitId) with { Position = tile, InsideCastle = null });

    public BattleForecast ForecastOf(int unitId, AttackChoice attack) => Forecaster.Of(
        With(unitId, attack.Destination), unitId, attack.Slot, attack.TargetId, attack.IsAssault);

    /// <summary>Returns what a unit can do with each item in the town where it is.</summary>
    public IReadOnlyList<TownOffer> OffersOf(int unitId, TownTab tab)
    {
        var unit = State.Unit(unitId);
        return tab switch
        {
            TownTab.Repair => TownOffers.ToRepair(unit),
            TownTab.Buy => TownOffers.ToBuy(State, unit, _holyBlood),
            TownTab.Sell => TownOffers.ToSell(unit),
            TownTab.Store => TownOffers.ToStore(unit),
            TownTab.TakeOut => TownOffers.ToTake(unit),
            _ => throw new ArgumentOutOfRangeException(nameof(tab)),
        };
    }

    /// <summary>Returns all that the player can know of a unit.</summary>
    public UnitSheet SheetOf(int unitId) => UnitSheet.Of(State, unitId, Forecaster, _holyBlood);

    /// <summary>Returns what a unit is to the player.</summary>
    public Allegiance SideOf(BattleUnit unit) => State.Armies[ChapterData.PlayerArmy].Relations[unit.Army];

    /// <summary>Returns a character by its ID, even if it is not in the battle.</summary>
    public CharacterData CharacterOf(int id) => _characters.Single(character => character.Id == id);

    /// <summary>Returns each stat of a unit but its HP, in the original's order, with what its equipment adds.</summary>
    public IReadOnlyList<(string Name, StatValue Value)> StatsOf(BattleUnit unit) =>
    [
        ("Strength", UnitStats.Strength(unit, _holyBlood)),
        ("Magic", UnitStats.Magic(unit, _holyBlood)),
        ("Skill", UnitStats.Skill(unit, _holyBlood)),
        ("Speed", UnitStats.Speed(unit, _holyBlood)),
        ("Luck", new StatValue(UnitStats.Luck(unit) ?? 0, 0)),
        ("Defense", UnitStats.Defense(unit, _holyBlood)),
        ("Resistance", UnitStats.Resistance(unit, _holyBlood)),
        ("Movement", UnitStats.Movement(unit)),
    ];

    public int SpeedOf(BattleUnit unit) => UnitStats.Speed(unit, _holyBlood).Total;

    /// <summary>Returns each stat of a unit, in the original's order, with what it has just gained.</summary>
    public IEnumerable<(string Name, int Value, int Gain)> StatsOf(BattleUnit unit, Stats gains) =>
    [
        ("HP", UnitStats.MaxHp(unit), gains.Hp),
        ("Strength", UnitStats.Strength(unit, _holyBlood).Total, gains.Strength),
        ("Magic", UnitStats.Magic(unit, _holyBlood).Total, gains.Magic),
        ("Skill", UnitStats.Skill(unit, _holyBlood).Total, gains.Skill),
        ("Speed", UnitStats.Speed(unit, _holyBlood).Total, gains.Speed),
        ("Luck", UnitStats.Luck(unit) ?? 0, gains.Luck),
        ("Defense", UnitStats.Defense(unit, _holyBlood).Total, gains.Defense),
        ("Resistance", UnitStats.Resistance(unit, _holyBlood).Total, gains.Resistance),
    ];

    private IReadOnlyList<BattleEvent> Keep(OrderResult result)
    {
        State = result.State;
        return result.Events;
    }
}
