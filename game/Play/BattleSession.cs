using Fe4.Core;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Core.Rules.Ai;
using Fe4.Core.Saves;

namespace Fe4.Game.Play;

/// <summary>The battle being played, and the rules it is played with.</summary>
public sealed class BattleSession
{
    private readonly IReadOnlyList<CharacterData> _characters;
    private readonly IReadOnlyList<ItemData> _items;
    private readonly TerrainData _terrain;
    // The portraits have the numbers of the characters, but for those that only talk. He has another one as a boy.
    private const int YoungOifey = 639;
    private const int Oifey = 39;

    private readonly HolyBloodData _holyBlood;
    private readonly string _chapter;
    private readonly RandomNumbers _random;
    private readonly BattleRunner _runner;
    private readonly ArmyAi _ai;
    private readonly BattleSetup _setup;
    private readonly EventRunner _events;
    private readonly DialogueData _dialogues;
    private readonly SkillDescriptions _skills;

    private BattleSession(
        string chapter,
        GameData data,
        CombatData combat,
        TerrainData terrain,
        HolyBloodData holyBlood,
        PlanData plans,
        CastleSeatData castleSeats,
        BattleSetup setup,
        EventRunner events,
        DialogueData dialogues,
        BackdropData backdrops,
        SkillDescriptions skills,
        ResumedGame? resumed,
        BattleState start)
    {
        IsResumed = resumed is not null;
        _random = resumed is null ? RandomNumbers.AtPowerOn() : new RandomNumbers(resumed.Luck);
        (_chapter, _items) = (chapter, data.Items);
        (_characters, _terrain, _holyBlood, State) = (data.Characters, terrain, holyBlood, resumed?.State ?? start);
        (_setup, _events, _dialogues, Backdrops, _skills) = (setup, events, dialogues, backdrops, skills);
        // The prologue is of the first generation.
        CastleSeats = castleSeats.FirstGeneration;
        Forecaster = new BattleForecaster(combat, terrain, holyBlood, data.Items);
        // The fights and the decisions of the enemies take their luck from the same place, as in the original.
        _runner = new BattleRunner(combat, terrain, holyBlood, data.Items, _random, events);
        _ai = new ArmyAi(plans, combat, terrain, holyBlood, _random, resumed?.Ai);
    }

    public BattleState State { get; private set; }

    /// <summary>Whether it goes on from a saved game, in the middle of the player's phase.</summary>
    public bool IsResumed { get; }

    public BattleForecaster Forecaster { get; }

    /// <summary>The pictures behind the conversations.</summary>
    public BackdropData Backdrops { get; }

    /// <summary>Those of this generation. See <see cref="CastleSeatData.SeatOf"/>.</summary>
    public int[] CastleSeats { get; }

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <param name="name">The chapter's, which its files have.</param>
    /// <param name="saved">What to go on with, or null to start the chapter. It throws the same if it does not fit the files.</param>
    public static BattleSession Load(string dataFolder, string name, ChapterData chapter, MapData map, SavedGame? saved = null)
    {
        var data = GameData.Load(dataFolder);
        var holyBlood = HolyBloodData.Load(Path.Combine(dataFolder, "holy-blood.json"));
        var terrain = TerrainData.Load(Path.Combine(dataFolder, "terrain.json"));
        var setup = new BattleSetup(data, holyBlood);
        var events = ChapterEvents.Load(Path.Combine(dataFolder, "chapters", $"{name}-events.json"), chapter);
        return new BattleSession(
            name,
            data,
            CombatData.Load(Path.Combine(dataFolder, "combat.json")),
            terrain,
            holyBlood,
            PlanData.Load(Path.Combine(dataFolder, "chapters", $"{name}-plans.json"), chapter),
            CastleSeatData.Load(Path.Combine(dataFolder, "castle-seats.json")),
            setup,
            new EventRunner(events, chapter, setup, terrain, holyBlood, data.Items),
            DialogueData.Load(Path.Combine(dataFolder, "chapters", $"{name}-dialogue.json")),
            BackdropData.Load(Path.Combine(dataFolder, "backdrops")),
            SkillDescriptions.Load(Path.Combine(dataFolder, "skills.json")),
            saved?.Resume(data, chapter, map),
            setup.Start(chapter, BattleMap.From(map)));
    }

    /// <summary>Goes on from another battle of the same chapter. For the tests.</summary>
    public void Restart(BattleState state) => State = state;

    /// <summary>Returns all that a saved game keeps. See <see cref="SavedGame.Of"/>.</summary>
    public SavedGame Save() => SavedGame.Of(_chapter, State, _random.State, _ai.Memory);

    /// <summary>Whether a unit has a staff with which it can heal now.</summary>
    public bool CanHeal(BattleUnit unit) => !Healing.StavesOf(unit, _holyBlood).IsEmpty;

    /// <summary>See <see cref="Equipment.ChoicesOf"/>.</summary>
    public IReadOnlyList<int> WeaponsToEquip(int unitId) => Equipment.ChoicesOf(State.Unit(unitId), _holyBlood);

    /// <summary>See <see cref="Healing.ChoicesInside"/>.</summary>
    public IReadOnlyList<HealChoice> HealsInside(BattleUnit unit) => Healing.ChoicesInside(State, unit, _holyBlood);

    /// <summary>Returns a conversation in English, or in Japanese if the extractor did not have the English ROM.</summary>
    /// <param name="dialogue">Where the ROM has it.</param>
    public IReadOnlyList<DialogueCue> ConversationOf(int dialogue) =>
        _dialogues.Conversations.TryGetValue(dialogue, out var conversation)
            ? conversation.English ?? conversation.Japanese
            : throw new InvalidDataException(
                $"The conversation {dialogue} is missing. Run the extractor again, as the README says.");

    /// <summary>Returns what a skill does, in the same language as the conversations. Null if the original says nothing.</summary>
    public string? DescriptionOf(Skill skill) => _skills.Of(skill) is { } text ? text.English ?? text.Japanese : null;

    /// <summary>Returns a character as if it had just come to the battle, to draw it in a scene.</summary>
    public BattleUnit ActorOf(int characterId) => _setup.Create(
        State.NextUnitId, new UnitPlacement(characterId, 0, 0, ChapterData.PlayerArmy, IsLeader: false, Ai: null, Formation: null));

    /// <summary>Returns the way that a unit takes in a scene. See <see cref="SceneRoute"/>.</summary>
    public IReadOnlyList<Tile> SceneRouteOf(BattleUnit unit, BattleMap map, Tile from, Tile to) =>
        SceneRoute.Between(map, _terrain, unit.Class.MovementType, from, to);

    /// <summary>Returns with whom a unit can talk from a tile.</summary>
    public IReadOnlyList<BattleUnit> TalkTargetsFrom(UnitChoices choices, Tile tile) => choices.TalkTargetsFrom(tile, _events);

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

    /// <summary>Returns where the marked enemies can attack in a battle, which may not be the one being played. See <see cref="DangerZone"/>.</summary>
    public IReadOnlySet<Tile> DangerIn(BattleState state, EnemyMarks marks) => marks.ZoneIn(state, _terrain, _holyBlood);

    /// <summary>The same, of all the enemies.</summary>
    /// <param name="own">That of the marked ones in the same battle.</param>
    public IReadOnlySet<Tile> DangerIn(BattleState state, EnemyMarks marks, IReadOnlySet<Tile> own) =>
        marks.WholeZoneIn(state, own, _terrain, _holyBlood);

    /// <summary>See <see cref="PossibleTalks.Of"/>.</summary>
    public IReadOnlyList<PossibleTalk> Talks => PossibleTalks.Of(State, _events);

    /// <summary>Returns what the original tells of a tile. See <see cref="TileSummary"/>.</summary>
    public TileSummary SummaryOf(Tile tile) => TileSummary.Of(State, tile, _terrain);

    public TerrainInfo TerrainOf(int id) => _terrain.Terrains.Single(terrain => terrain.Id == id);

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

    /// <summary>See <see cref="UnitList.Of"/>.</summary>
    public UnitList ListUnits(UnitList? before) => UnitList.Of(State, Forecaster, _holyBlood, _items, before);

    /// <summary>See <see cref="UnitList.SortedBy"/>.</summary>
    public UnitList Sort(UnitList list, UnitListSort sort) => list.SortedBy(sort, _items);

    /// <summary>Returns what a unit is to the player.</summary>
    public Allegiance SideOf(BattleUnit unit) => State.Armies[ChapterData.PlayerArmy].Relations[unit.Army];

    /// <summary>Returns who has a portrait, or null if the original gives it no name.</summary>
    public CharacterData? SpeakerOf(int portrait) =>
        _characters.SingleOrDefault(character => character.Id == (portrait == YoungOifey ? Oifey : portrait));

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

    /// <summary>Returns each stat of a unit, in the original's order, as it was before a level and as it is now.</summary>
    /// <param name="unit">With what the level gave it.</param>
    public IEnumerable<(string Name, int Before, int Value, int Gain)> StatsOf(BattleUnit unit, Stats gains)
    {
        var own = unit.PersonalStats
            ?? throw new InvalidOperationException($"Unit {unit.Id} gained a level without stats of its own. Check who the rules give experience to.");
        // Some have a limit, so what is shown may not go up as much as what the unit has.
        var before = unit with
        {
            PersonalStats = new Stats(
                own.Hp - gains.Hp,
                own.Strength - gains.Strength,
                own.Magic - gains.Magic,
                own.Skill - gains.Skill,
                own.Speed - gains.Speed,
                own.Defense - gains.Defense,
                own.Resistance - gains.Resistance,
                own.Luck - gains.Luck),
        };
        return
        [
            Row("HP", UnitStats.MaxHp, gains.Hp),
            Row("Strength", one => UnitStats.Strength(one, _holyBlood).Total, gains.Strength),
            Row("Magic", one => UnitStats.Magic(one, _holyBlood).Total, gains.Magic),
            Row("Skill", one => UnitStats.Skill(one, _holyBlood).Total, gains.Skill),
            Row("Speed", one => UnitStats.Speed(one, _holyBlood).Total, gains.Speed),
            Row("Luck", one => UnitStats.Luck(one) ?? 0, gains.Luck),
            Row("Defense", one => UnitStats.Defense(one, _holyBlood).Total, gains.Defense),
            Row("Resistance", one => UnitStats.Resistance(one, _holyBlood).Total, gains.Resistance),
        ];

        (string, int, int, int) Row(string name, Func<BattleUnit, int> valueOf, int gain) => (name, valueOf(before), valueOf(unit), gain);
    }

    private IReadOnlyList<BattleEvent> Keep(OrderResult result)
    {
        State = result.State;
        return result.Events;
    }
}
