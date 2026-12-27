using System.Collections.Immutable;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules.Ai;

namespace Fe4.Core.Saves;

/// <summary>
/// All that a battle needs to go on as if it had never stopped, without what the game's data already says. Any change to
/// what it keeps, or to what that means, needs another <see cref="SaveFile.Version"/>.
/// </summary>
public sealed record SavedGame
{
    /// <summary>The name of the chapter, which its files have.</summary>
    public required string Chapter { get; init; }

    public required int Turn { get; init; }

    public required int[] LuckTable { get; init; }

    public required int LuckPosition { get; init; }

    public required AiMemory Ai { get; init; }

    public required int OpenAreas { get; init; }

    public required int NextUnitId { get; init; }

    public required SavedTile[] ReplacedTiles { get; init; }

    public required SortedDictionary<int, int> CastleOwners { get; init; }

    public required SortedDictionary<int, int> GoldLeft { get; init; }

    public required int[] DestroyedLocations { get; init; }

    public required int[] ClosedVillages { get; init; }

    public required int[] TakenDrops { get; init; }

    public required int[] PastEvents { get; init; }

    public required int[] LastingEvents { get; init; }

    public required SavedGroup[] LeaderlessGroups { get; init; }

    public required SavedItem[] SecondhandStock { get; init; }

    public required SavedUnit[] Units { get; init; }

    /// <summary>Takes a battle at a moment when it can be saved. See <see cref="BattleState.CanSave"/>.</summary>
    /// <param name="chapter">See <see cref="Chapter"/>.</param>
    /// <param name="luck">The state of the numbers that the fights and the AI use.</param>
    /// <param name="ai">See <see cref="ArmyAi.Memory"/>.</param>
    public static SavedGame Of(string chapter, BattleState state, RandomState luck, AiMemory ai)
    {
        if (!state.CanSave)
        {
            throw new InvalidOperationException(
                "The game can only be saved in the player's phase, before any of its units acts, and while the battle goes on. "
                + $"Check {nameof(BattleState)}.{nameof(BattleState.CanSave)} first.");
        }

        return new SavedGame
        {
            Chapter = chapter,
            Turn = state.Turn,
            LuckTable = [.. luck.Table],
            LuckPosition = luck.Position,
            Ai = ai,
            OpenAreas = state.OpenAreas,
            NextUnitId = state.NextUnitId,
            ReplacedTiles =
            [
                .. state.Map.ReplacedTiles.Select(tile => new SavedTile(tile.Key.X, tile.Key.Y, tile.Value))
                    .OrderBy(tile => (tile.Y, tile.X)),
            ],
            CastleOwners = new(state.CastleOwners),
            GoldLeft = new(state.GoldLeft),
            DestroyedLocations = [.. state.DestroyedLocations.Order()],
            ClosedVillages = [.. state.ClosedVillages.Order()],
            TakenDrops = [.. state.TakenDrops.Order()],
            PastEvents = [.. state.PastEvents.Order()],
            LastingEvents = [.. state.LastingEvents.Order()],
            LeaderlessGroups = [.. state.LeaderlessGroups.Order().Select(group => new SavedGroup(group.Army, group.Group))],
            SecondhandStock = [.. state.SecondhandStock.Select(SavedItem.Of)],
            Units = [.. state.Units.Concat(state.UnitsInside).Select(SavedUnit.Of)],
        };
    }

    /// <summary>Returns the battle as it was, or throws <see cref="InvalidDataException"/> if it does not fit the data.</summary>
    /// <param name="data">The game's tables.</param>
    /// <param name="chapter">The one that <see cref="Chapter"/> names.</param>
    /// <param name="map">That chapter's, as it starts.</param>
    public ResumedGame Resume(GameData data, ChapterData chapter, MapData map)
    {
        try
        {
            Validate(chapter);
            return new ResumedGame(StateWith(data, chapter, map), new RandomState(LuckTable, LuckPosition), Ai);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"The saved game does not fit the data of the chapter \"{Chapter}\". {error.Message} Run the extractor again, as "
                + "the README says, or use another saved game.",
                error);
        }
    }

    private BattleState StateWith(GameData data, ChapterData chapter, MapData map)
    {
        var characters = data.Characters.ToDictionary(row => row.Id);
        var classes = data.Classes.ToDictionary(row => row.Id);
        var items = data.Items.ToDictionary(row => row.Id);
        var start = BattleMap.From(map);
        BattleSetup.RequireMapOf(chapter, start);
        var state = new BattleState(
            start.WithTiles(ReplacedTiles.Select(tile => KeyValuePair.Create(new Tile(tile.X, tile.Y), tile.Number))),
            chapter.Armies,
            Units.Select(RestoreUnit),
            chapter.Locations,
            OpenAreas,
            CastleOwners.ToImmutableDictionary(),
            [.. TakenDrops],
            Turn);
        state = GoldLeft.Aggregate(state, (before, village) => before.WithGoldLeft(village.Key, village.Value));
        state = DestroyedLocations.Aggregate(state, (before, location) => before.WithDestroyed(location));
        state = ClosedVillages.Aggregate(state, (before, village) => before.WithClosedVillage(village));
        state = PastEvents.Aggregate(state, (before, number) => before.WithPastEvent(number));
        state = LastingEvents.Aggregate(state, (before, number) => before.WithLastingEvent(number));
        state = LeaderlessGroups.Aggregate(state, (before, group) => before.WithLeaderlessGroup(group.Army, group.Group));
        return state
            .WithSecondhandStock([.. SecondhandStock.Select(item => item.Restore(items))])
            .WithNextUnitId(NextUnitId);

        BattleUnit RestoreUnit(SavedUnit saved)
        {
            var unit = saved.Restore(characters, classes, items);
            // Earlier saves omitted the implicit formation slot of starting groups.
            if (unit.Formation is null && (uint)unit.Id < chapter.StartingUnits.Length)
            {
                var placement = chapter.StartingUnits[unit.Id];
                if (placement.CharacterId == unit.Character.Id && placement.Ai is not null)
                {
                    return unit with { Formation = BattleSetup.GroupSlot(placement) };
                }
            }

            return unit;
        }
    }

    /// <summary>Checks what would only fail later, in the middle of the battle.</summary>
    private void Validate(ChapterData chapter)
    {
        // The file's format does not tell when a list has nothing in one of its places.
        Require(
            !ReplacedTiles.Contains(null)
                && !LeaderlessGroups.Contains(null)
                && !SecondhandStock.Contains(null)
                && Units.All(unit => unit is not null && !unit.Inventory.Contains(null) && !unit.StoredItems.Contains(null)),
            "One of its lists has an empty place.");
        var castles = chapter.Locations.Where(place => place.Kind == LocationKind.Castle).Select(place => place.Id).ToHashSet();
        var villages = chapter.Locations.Where(place => place.Kind == LocationKind.Village).Select(place => place.Id).ToHashSet();
        Require(Turn is > 0 and <= BattleState.LastTurn, $"The turn {Turn} is not from 1 to {BattleState.LastTurn}.");
        Require(
            CastleOwners.All(owner => castles.Contains(owner.Key) && owner.Value >= 0 && owner.Value < chapter.Armies.Length),
            "It has a castle or an owner that is not in the chapter.");
        Require(
            villages.SetEquals(GoldLeft.Keys) && villages.IsSupersetOf(ClosedVillages),
            "Its villages are not those of the chapter.");
        Require(
            DestroyedLocations.All(id => castles.Contains(id) || villages.Contains(id)),
            "It has a destroyed location that is not in the chapter.");
        Require(
            ReplacedTiles.All(tile => tile.Number is >= 0 and < MapData.TileCount), "It has a tile that does not exist.");
        Require(
            Ai.DestinationRows.All(row => row is >= byte.MinValue and <= byte.MaxValue)
                && Ai.AttackTerrain is >= 0 and < TerrainData.TerrainCount,
            "What the enemies remember has an invalid row byte or terrain.");
        Require(Units.All(unit => unit.Id < NextUnitId), $"The next unit cannot have the number {NextUnitId}.");
        Require(
            LeaderlessGroups.All(group => group.Army >= 0 && group.Army < chapter.Armies.Length),
            "It has a group of an army that is not in the chapter.");
        foreach (var unit in Units)
        {
            Require(
                unit.Army >= 0 && unit.Army < chapter.Armies.Length && Enum.IsDefined(unit.Status),
                $"Unit {unit.Id} has an army or a status that does not exist.");
            Require(
                unit.InsideCastle is not { } castle || castles.Contains(castle),
                $"Unit {unit.Id} is inside castle {unit.InsideCastle}, which is not in the chapter.");
            Require(
                unit.EquippedSlot is not { } slot || (slot >= 0 && slot < unit.Inventory.Length),
                $"Unit {unit.Id} has no item in place {unit.EquippedSlot}, which it has equipped.");
        }

        Require(Units.Any(unit => unit.Army == ChapterData.PlayerArmy), "The player has no units.");
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }
}

/// <summary>A battle to go on with: its rules need these numbers, and its AI this memory.</summary>
public sealed record ResumedGame(BattleState State, RandomState Luck, AiMemory Ai);

/// <param name="Number">Of the tile that is there now.</param>
public sealed record SavedTile(int X, int Y, int Number);

/// <summary>See <see cref="BattleState.LeaderlessGroups"/>.</summary>
public sealed record SavedGroup(int Army, int Group);
