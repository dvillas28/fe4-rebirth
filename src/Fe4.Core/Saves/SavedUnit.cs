using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Core.Saves;

/// <summary>
/// A <see cref="BattleUnit"/> of a saved game. Its character and its class are saved by their IDs. It leaves out what no unit
/// has when the game can be saved: a second move, a town that it visits and a gate that it must leave.
/// </summary>
public sealed record SavedUnit
{
    public required int Id { get; init; }

    public required int Character { get; init; }

    public required int Class { get; init; }

    public required int Level { get; init; }

    public required int Experience { get; init; }

    public Stats? PersonalStats { get; init; }

    public required int Hp { get; init; }

    public required int Army { get; init; }

    public required int X { get; init; }

    public required int Y { get; init; }

    public int? InsideCastle { get; init; }

    public required SavedItem[] Inventory { get; init; }

    public required SavedItem[] StoredItems { get; init; }

    public int? EquippedSlot { get; init; }

    public required bool HasActed { get; init; }

    public required bool IsMiracleReady { get; init; }

    public required int Wins { get; init; }

    public required int Gold { get; init; }

    public required UnitStatus Status { get; init; }

    public required int StatusTurnsLeft { get; init; }

    public required bool IsLeader { get; init; }

    public int? Ai { get; init; }

    public int? Formation { get; init; }

    public int? LoverId { get; init; }

    public int? TalkTargetId { get; init; }

    internal static SavedUnit Of(BattleUnit unit) => new()
    {
        Id = unit.Id,
        Character = unit.Character.Id,
        Class = unit.Class.Id,
        Level = unit.Level,
        Experience = unit.Experience,
        PersonalStats = unit.PersonalStats,
        Hp = unit.Hp,
        Army = unit.Army,
        X = unit.Position.X,
        Y = unit.Position.Y,
        InsideCastle = unit.InsideCastle,
        Inventory = [.. unit.Inventory.Select(SavedItem.Of)],
        StoredItems = [.. unit.StoredItems.Select(SavedItem.Of)],
        EquippedSlot = unit.EquippedSlot,
        HasActed = unit.HasActed,
        IsMiracleReady = unit.IsMiracleReady,
        Wins = unit.Wins,
        Gold = unit.Gold,
        Status = unit.Status,
        StatusTurnsLeft = unit.StatusTurnsLeft,
        IsLeader = unit.IsLeader,
        Ai = unit.Ai,
        Formation = unit.Formation,
        LoverId = unit.LoverId,
        TalkTargetId = unit.TalkTargetId,
    };

    internal BattleUnit Restore(
        IReadOnlyDictionary<int, CharacterData> characters,
        IReadOnlyDictionary<int, ClassData> classes,
        IReadOnlyDictionary<int, ItemData> items) => new()
        {
            Id = Id,
            Character = SavedRows.Find(characters, Character, "character"),
            Class = SavedRows.Find(classes, Class, "class"),
            Level = Level,
            Experience = Experience,
            PersonalStats = PersonalStats,
            Hp = Hp,
            Army = Army,
            Position = new Tile(X, Y),
            InsideCastle = InsideCastle,
            Inventory = [.. Inventory.Select(item => item.Restore(items))],
            StoredItems = [.. StoredItems.Select(item => item.Restore(items))],
            EquippedSlot = EquippedSlot,
            HasActed = HasActed,
            IsMiracleReady = IsMiracleReady,
            Wins = Wins,
            Gold = Gold,
            Status = Status,
            StatusTurnsLeft = StatusTurnsLeft,
            IsLeader = IsLeader,
            Ai = Ai,
            Formation = Formation,
            LoverId = LoverId,
            TalkTargetId = TalkTargetId,
        };
}

/// <summary>Looks for what a saved game refers to in the game's tables.</summary>
internal static class SavedRows
{
    public static T Find<T>(IReadOnlyDictionary<int, T> rows, int id, string name) => rows.TryGetValue(id, out var row)
        ? row
        : throw new InvalidDataException($"There is no {name} {id}.");
}
