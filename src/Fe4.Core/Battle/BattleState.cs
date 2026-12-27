using System.Collections.Immutable;
using Fe4.Core.Data;

namespace Fe4.Core.Battle;

/// <summary>A battlefield at one moment. It never changes: whatever happens gives a new one.</summary>
public sealed class BattleState
{
    /// <summary>How far below a castle its gate is. The castle's own tile is where a unit stands to guard it.</summary>
    public const int GateDistance = 2;

    /// <summary>The turns stop counting here, but the battle goes on.</summary>
    public const int LastTurn = 999;

    private ImmutableDictionary<int, BattleUnit> _unitsById;
    private ImmutableDictionary<Tile, BattleUnit> _unitsByTile;

    /// <param name="units">Those with a <see cref="BattleUnit.InsideCastle"/> start inside.</param>
    /// <param name="armies">In the order of their numbers. The player's is the first.</param>
    /// <param name="openAreas">See <see cref="OpenAreas"/>. A chapter starts with all of them closed.</param>
    /// <param name="castleOwners">See <see cref="CastleOwners"/>. If null, each army has its home castle, as chapters start.</param>
    /// <param name="takenDrops">See <see cref="TakenDrops"/>. If null, none.</param>
    /// <param name="turn">See <see cref="Turn"/>.</param>
    /// <param name="activeArmy">See <see cref="ActiveArmy"/>.</param>
    public BattleState(
        BattleMap map,
        IEnumerable<ArmyData> armies,
        IEnumerable<BattleUnit> units,
        IEnumerable<LocationData>? locations = null,
        int openAreas = 0,
        ImmutableDictionary<int, int>? castleOwners = null,
        ImmutableHashSet<int>? takenDrops = null,
        int turn = 0,
        int activeArmy = ChapterData.PlayerArmy)
    {
        Map = map;
        Locations = [.. locations ?? []];
        Turn = turn;
        ActiveArmy = activeArmy;
        OpenAreas = openAreas;
        Armies = [.. armies];
        (Units, UnitsInside) = Split(units);
        NextUnitId = AllUnits.Select(unit => unit.Id + 1).DefaultIfEmpty().Max();
        CastleOwners = castleOwners ?? HomeCastles(Armies);
        TakenDrops = takenDrops ?? [];

        GoldLeft = Locations.Where(place => place.Kind == LocationKind.Village)
            .ToImmutableDictionary(place => place.Id, place => place.Gold);
        (_unitsById, _unitsByTile) = Index();
    }

    /// <summary>As it is now. It changes with <see cref="LocationData.Damage"/>.</summary>
    public BattleMap Map { get; private set; }

    /// <summary>The areas of the map where the player's units can stop, one per bit, as <see cref="BattleMap.AreasAt"/>.</summary>
    public int OpenAreas { get; }

    /// <summary>Castles and villages.</summary>
    public ImmutableArray<LocationData> Locations { get; }

    /// <summary>The army that has each castle, by their numbers. A castle that nobody has is not here.</summary>
    public ImmutableDictionary<int, int> CastleOwners { get; private set; }

    /// <summary>
    /// The items that the player already got from defeating someone, by their <see cref="CharacterData.DropId"/>. Nobody
    /// gives them again.
    /// </summary>
    public ImmutableHashSet<int> TakenDrops { get; private set; }

    /// <summary>What is left in each village for those who raid it, by the number of its location.</summary>
    public ImmutableDictionary<int, int> GoldLeft { get; private set; }

    /// <summary>The castles and villages that nobody can use any more, by their numbers.</summary>
    public ImmutableHashSet<int> DestroyedLocations { get; private set; } = [];

    /// <summary>The villages that someone already visited, by their numbers. Nobody else can, nor raid them.</summary>
    public ImmutableHashSet<int> ClosedVillages { get; private set; } = [];

    /// <summary>What the units sold, by <see cref="InventoryItem.Number"/>. All the secondhand shops have the same.</summary>
    public ImmutableArray<InventoryItem> SecondhandStock { get; private set; } = [];

    /// <summary>What has already happened in the chapter, by the numbers that <see cref="IfEventHappened"/> uses.</summary>
    public ImmutableHashSet<int> PastEvents { get; private set; } = [];

    /// <summary>What has happened that the next chapters also know, by the numbers that <see cref="RememberForever"/> uses.</summary>
    public ImmutableHashSet<int> LastingEvents { get; private set; } = [];

    /// <summary>The groups whose leader was defeated: the number of the army and the <see cref="BattleUnit.Ai"/>.</summary>
    public ImmutableHashSet<(int Army, int Group)> LeaderlessGroups { get; private set; } = [];

    /// <summary>Counted from 1. 0 if the battle has not begun.</summary>
    public int Turn { get; private set; }

    /// <summary>The army whose phase it is, by its number.</summary>
    public int ActiveArmy { get; private set; }

    /// <summary>Whether the battle goes on. Once it ends, nobody can give more orders.</summary>
    public BattleOutcome Outcome { get; private set; }

    public ImmutableArray<ArmyData> Armies { get; }

    /// <summary>Those on the map, in the order they joined the battle.</summary>
    public ImmutableArray<BattleUnit> Units { get; private set; }

    /// <summary>Those inside a castle, in the order they joined the battle. Several can share one.</summary>
    public ImmutableArray<BattleUnit> UnitsInside { get; private set; }

    /// <summary>Those on the map and those inside a castle, in the order they joined the battle.</summary>
    public IEnumerable<BattleUnit> AllUnits =>
        UnitsInside.IsEmpty ? Units : Units.Concat(UnitsInside).OrderBy(unit => unit.Id);

    /// <summary>The number of the next unit that joins the battle. Those who left never give theirs to another.</summary>
    public int NextUnitId { get; private set; }

    /// <summary>
    /// Whether the player can save the game. The original only offers it in the player's phase, until the first unit ends its
    /// action.
    /// </summary>
    public bool CanSave => Turn is > 0 and <= LastTurn
        && Outcome == BattleOutcome.Undecided
        && ActiveArmy == ChapterData.PlayerArmy
        && AllUnits.Any(unit => unit.Army == ChapterData.PlayerArmy)
        && AllUnits.All(unit => !(unit.HasActed && unit.Army == ChapterData.PlayerArmy)
            && unit is { CantoMovement: null, VisitedCastle: null, MustLeaveGate: false });

    public BattleUnit Unit(int id) => _unitsById.TryGetValue(id, out var unit)
        ? unit
        : throw new ArgumentException($"There is no unit {id} in the battle.", nameof(id));

    /// <summary>Returns who is on a tile, or null if there is nobody. Those inside a castle are on none.</summary>
    public BattleUnit? UnitAt(Tile tile) => _unitsByTile.GetValueOrDefault(tile);

    /// <summary>What a unit's army is to another's. It decides who can fight and who lets whom through.</summary>
    public Allegiance RelationBetween(BattleUnit unit, BattleUnit other) => Armies[unit.Army].Relations[other.Army];

    /// <summary>Whether a unit stands on the tile of a castle that is its army's or an ally's.</summary>
    public bool IsGuarding(BattleUnit unit)
    {
        var castle = Locations.FirstOrDefault(location =>
            location.Kind == LocationKind.Castle && new Tile(location.X, location.Y) == unit.Position);
        return castle is not null
            && CastleOwners.TryGetValue(castle.Id, out var owner)
            && Armies[owner].Relations[unit.Army] is Allegiance.Own or Allegiance.Allied;
    }

    /// <summary>Whether a unit guards a castle and another is at the gate of that same castle.</summary>
    public bool IsAcrossGate(BattleUnit guard, BattleUnit other) =>
        IsGuarding(guard) && other.Position == guard.Position with { Y = guard.Position.Y + GateDistance };

    /// <summary>
    /// Returns the battlefield with a unit in place of the one with its same number. It can go into a castle or out of one.
    /// </summary>
    public BattleState With(BattleUnit unit)
    {
        var old = Unit(unit.Id);
        return (old.InsideCastle, unit.InsideCastle) is (null, null)
            ? WithUnits(Units.Replace(old, unit))
            : WithAllUnits([.. AllUnits.Select(other => other.Id == unit.Id ? unit : other)]);
    }

    /// <summary>Returns the battlefield with other units on the map. Those inside a castle stay.</summary>
    public BattleState WithUnits(IEnumerable<BattleUnit> units) => WithAllUnits([.. units, .. UnitsInside]);

    /// <summary>Returns the battlefield with other units, on the map and inside the castles.</summary>
    public BattleState WithAllUnits(IEnumerable<BattleUnit> units) => Change(state =>
    {
        (state.Units, state.UnitsInside) = Split(units);
        (state._unitsById, state._unitsByTile) = state.Index();
    });

    /// <summary>Returns the battlefield after a unit joins, which goes in the order of its number.</summary>
    public BattleState WithArrival(BattleUnit unit)
    {
        var after = WithUnits(Units.Add(unit).OrderBy(other => other.Id));
        return after.Change(state => state.NextUnitId = Math.Max(NextUnitId, unit.Id + 1));
    }

    /// <summary>Returns the battlefield as if others had joined and left. See <see cref="NextUnitId"/>.</summary>
    internal BattleState WithNextUnitId(int id) => Change(state => state.NextUnitId = id);

    /// <summary>Returns the same battlefield in the phase of an army.</summary>
    public BattleState WithPhase(int turn, int army) => Change(state => (state.Turn, state.ActiveArmy) = (turn, army));

    /// <summary>Returns the battlefield after the player gets what someone had.</summary>
    /// <param name="drop">Its <see cref="CharacterData.DropId"/>.</param>
    public BattleState WithTakenDrop(int drop) => Change(state => state.TakenDrops = TakenDrops.Add(drop));

    /// <summary>Returns the battlefield after an army takes a castle.</summary>
    /// <param name="castle">The number of its location.</param>
    public BattleState WithCastleOwner(int castle, int army) =>
        Change(state => state.CastleOwners = CastleOwners.SetItem(castle, army));

    /// <summary>Returns the battlefield after some tiles of its map are replaced.</summary>
    public BattleState WithTiles(TileChange change) => Change(state => state.Map = Map.With(change));

    /// <summary>Returns the battlefield after a village is left with some gold.</summary>
    /// <param name="village">The number of its location.</param>
    public BattleState WithGoldLeft(int village, int gold) => Change(state => state.GoldLeft = GoldLeft.SetItem(village, gold));

    /// <summary>Returns the battlefield after a castle or a village is destroyed.</summary>
    /// <param name="location">Its number.</param>
    public BattleState WithDestroyed(int location) =>
        Change(state => state.DestroyedLocations = DestroyedLocations.Add(location));

    /// <summary>Returns the battlefield after someone visits a village. See <see cref="ClosedVillages"/>.</summary>
    /// <param name="village">The number of its location.</param>
    public BattleState WithClosedVillage(int village) =>
        Change(state => state.ClosedVillages = ClosedVillages.Add(village));

    /// <summary>Returns the battlefield with other items for sale. See <see cref="SecondhandStock"/>.</summary>
    public BattleState WithSecondhandStock(ImmutableArray<InventoryItem> stock) => Change(state => state.SecondhandStock = stock);

    /// <summary>Returns the battlefield once something has happened. See <see cref="PastEvents"/>.</summary>
    public BattleState WithPastEvent(int number) => Change(state => state.PastEvents = PastEvents.Add(number));

    /// <summary>Returns the battlefield as if something had not happened. See <see cref="PastEvents"/>.</summary>
    public BattleState WithoutPastEvent(int number) => Change(state => state.PastEvents = PastEvents.Remove(number));

    /// <summary>Returns the battlefield once something has happened. See <see cref="LastingEvents"/>.</summary>
    public BattleState WithLastingEvent(int number) =>
        Change(state => state.LastingEvents = LastingEvents.Add(number));

    /// <summary>Returns the battlefield once the battle ends.</summary>
    public BattleState WithOutcome(BattleOutcome outcome) => Change(state => state.Outcome = outcome);

    /// <summary>Returns the battlefield after a group loses its leader. See <see cref="LeaderlessGroups"/>.</summary>
    public BattleState WithLeaderlessGroup(int army, int group) =>
        Change(state => state.LeaderlessGroups = LeaderlessGroups.Add((army, group)));

    /// <summary>Returns the tile by which a unit enters a castle or a village.</summary>
    public static Tile EntranceOf(LocationData place) =>
        new(place.X, place.Kind == LocationKind.Castle ? place.Y + GateDistance : place.Y);

    /// <summary>Returns who guards a castle, or null if nobody does.</summary>
    public BattleUnit? GuardOf(LocationData castle) =>
        UnitAt(new Tile(castle.X, castle.Y)) is { } unit && IsGuarding(unit) ? unit : null;

    /// <summary>
    /// Returns the number of the tile that shows who has a castle, or null if the map keeps its own: when nobody has the
    /// castle, when it is destroyed, or when it has no banner.
    /// </summary>
    public int? BannerOf(LocationData castle) => castle.Banner is { } banner
        && !DestroyedLocations.Contains(castle.Id)
        && CastleOwners.TryGetValue(castle.Id, out var owner)
            ? banner.Of(Armies[ChapterData.PlayerArmy].Relations[owner])
            : null;

    /// <summary>Returns the tile by which an army's units enter its home castle, or null if it has none.</summary>
    public Tile? HomeGateOf(int army) => Armies[army].HomeCastle is { } home
        && Locations.FirstOrDefault(location => location.Id == home) is { } castle
            ? EntranceOf(castle)
            : null;

    /// <summary>Whether a tile is the gate of an army's home castle, and the castle is still its own.</summary>
    public bool IsOwnHomeGate(Tile tile, int army) => tile == HomeGateOf(army)
        && CastleOwners.TryGetValue(Armies[army].HomeCastle!.Value, out var owner)
        && owner == army;

    /// <summary>Whether a village can still be visited or raided.</summary>
    public bool IsOpenVillage(LocationData place) => place.Kind == LocationKind.Village
        && !DestroyedLocations.Contains(place.Id)
        && !ClosedVillages.Contains(place.Id);

    private BattleState Change(Action<BattleState> change)
    {
        var copy = (BattleState)MemberwiseClone();
        change(copy);
        return copy;
    }

    /// <summary>Finds the units by number and by tile, and throws if any of them cannot be there.</summary>
    private (ImmutableDictionary<int, BattleUnit> ById, ImmutableDictionary<Tile, BattleUnit> ByTile) Index()
    {
        var byId = ImmutableDictionary.CreateBuilder<int, BattleUnit>();
        var byTile = ImmutableDictionary.CreateBuilder<Tile, BattleUnit>();
        foreach (var unit in Units.Concat(UnitsInside))
        {
            var (x, y) = (unit.Position.X, unit.Position.Y);
            Require(byId.TryAdd(unit.Id, unit), $"The unit number {unit.Id} is repeated.");
            Require(Map.Contains(unit.Position), $"Unit {unit.Id} is at ({x}, {y}), off the {Map.Width}x{Map.Height} map.");
            Require(
                unit.Army >= 0 && unit.Army < Armies.Length,
                $"Unit {unit.Id} belongs to army {unit.Army}, which does not exist.");
            Require(
                unit.InsideCastle is not null || byTile.TryAdd(unit.Position, unit),
                $"Units {byTile.GetValueOrDefault(unit.Position)?.Id} and {unit.Id} are both at ({x}, {y}).");
        }

        return (byId.ToImmutable(), byTile.ToImmutable());
    }

    private static (ImmutableArray<BattleUnit> OnMap, ImmutableArray<BattleUnit> Inside) Split(IEnumerable<BattleUnit> units)
    {
        var places = units.ToLookup(unit => unit.InsideCastle is not null);
        return ([.. places[false]], [.. places[true].OrderBy(unit => unit.Id)]);
    }

    private static ImmutableDictionary<int, int> HomeCastles(ImmutableArray<ArmyData> armies)
    {
        var owners = ImmutableDictionary.CreateBuilder<int, int>();
        for (var i = 0; i < armies.Length; i++)
        {
            if (armies[i].HomeCastle is { } home)
            {
                owners[home] = i;
            }
        }

        return owners.ToImmutable();
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidOperationException(problem);
        }
    }
}

public enum BattleOutcome
{
    Undecided,
    Won,
    Lost,
}
