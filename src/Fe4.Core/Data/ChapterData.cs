using System.Text.Json;

namespace Fe4.Core.Data;

/// <summary>Who is on a chapter's map: its armies, castles, villages and units.</summary>
/// <param name="MapWidth">In tiles.</param>
/// <param name="MapHeight">In tiles.</param>
/// <param name="Armies">In the order of their numbers. The player's is the first.</param>
/// <param name="StartingUnits">On the map from the first turn.</param>
/// <param name="ArrivingUnits">A group that an event brings later.</param>
public sealed record ChapterData(
    int MapWidth,
    int MapHeight,
    ArmyData[] Armies,
    LocationData[] Locations,
    UnitPlacement[] StartingUnits,
    UnitPlacement[] ArrivingUnits)
{
    public const int PlayerArmy = 0;

    /// <summary>What a unit is to the player.</summary>
    public Allegiance SideOf(UnitPlacement unit) => Armies[PlayerArmy].Relations[unit.Army];

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static ChapterData Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var chapter = JsonSerializer.Deserialize<ChapterData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            chapter.Validate();
            return chapter;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException($"{path} is not a valid chapter. {error.Message} Run the extractor again, as the README says.", error);
        }
    }

    /// <summary>Throws if something is missing, off the map or refers to nothing.</summary>
    public void Validate()
    {
        Require(MapWidth > 0 && MapHeight > 0, $"The size {MapWidth}x{MapHeight} is not valid.");
        Require(Armies is { Length: > 0 }, "There are no armies.");
        Require(Locations is not null, "The locations are missing.");
        Require(StartingUnits is { Length: > 0 }, "There are no starting units.");
        Require(ArrivingUnits is not null, "The arriving units are missing.");

        foreach (var location in Locations!)
        {
            Require(location is not null, "A location is empty.");
            RequireOnMap(location!.X, location.Y, $"Location {location.Id}");
            Require(location.Gold >= 0, $"Location {location.Id} has {location.Gold} gold.");
            Require(location.Damage is not null, $"Location {location.Id} is missing 'damage'.");
            ValidateDamage(location, location.Damage!);
            if (location.Kind == LocationKind.Castle)
            {
                Require(location.JapaneseName is not null, $"Castle {location.Id} is missing 'japaneseName'.");
                Require(location.Services is not null, $"Castle {location.Id} is missing 'services'.");
                Require(location.Banner is not null, $"Castle {location.Id} is missing 'banner'.");
                Require(location.TownSong is not null, $"Castle {location.Id} is missing 'townSong'.");
            }
            else
            {
                Require(location.Closed is not null, $"Village {location.Id} is missing 'closed'.");
            }

            if (location.Banner is { } banner)
            {
                Require(location.Kind == LocationKind.Castle, $"Location {location.Id} has a banner, but it is not a castle.");
                RequireOnMap(banner.X, banner.Y, $"The banner of location {location.Id}");
                Require(
                    Enum.GetValues<Allegiance>().Select(banner.Of).All(tile => tile is >= 0 and < MapData.TileCount),
                    $"The banner of location {location.Id} has a tile that does not exist.");
            }

            if (location.Closed is { } closed)
            {
                Require(location.Kind == LocationKind.Village, $"Location {location.Id} closes, but it is not a village.");
                Require(
                    closed.Tiles is not null && closed.Tiles.All(row => row is not null),
                    $"The change of the map when location {location.Id} closes is empty.");
                ValidateTiles(closed, $"The closed location {location.Id}");
            }
        }

        Require(
            Locations.Select(location => location.Id).Distinct().Count() == Locations.Length,
            "The number of a location is repeated.");
        ValidateArmies();
        foreach (var unit in StartingUnits!.Concat(ArrivingUnits!))
        {
            Require(unit is not null, "A unit is empty.");
            RequireOnMap(unit!.X, unit.Y, $"Character {unit.CharacterId}");
            Require(
                unit.Army >= 0 && unit.Army < Armies!.Length,
                $"Character {unit.CharacterId} belongs to army {unit.Army}, which does not exist.");
            Require(unit.Army == PlayerArmy || unit.Ai is not null, $"Character {unit.CharacterId} is missing 'ai'.");
        }

        var shared = StartingUnits!.GroupBy(unit => (unit.X, unit.Y)).FirstOrDefault(tile => tile.Count() > 1);
        Require(shared is null, $"Two units start at {shared?.Key}.");
    }

    private void ValidateDamage(LocationData location, TileChange[] damage)
    {
        var raids = location.Kind == LocationKind.Castle ? 1 : location.RaidsFor(location.Gold);
        Require(
            damage.Length == raids && damage.All(change => change?.Tiles is not null && change.Tiles.All(row => row is not null)),
            $"The damage of location {location.Id} needs {raids} changes of the map, but has {damage.Length} or some are empty.");
        foreach (var change in damage)
        {
            ValidateTiles(change, $"The damage of location {location.Id}");
        }
    }

    private void ValidateTiles(TileChange change, string name)
    {
        foreach (var (x, y, number) in change.Changed)
        {
            RequireOnMap(x, y, name);
            Require(number is >= 0 and < MapData.TileCount, $"{name} has the tile {number}, which does not exist.");
        }
    }

    private void ValidateArmies()
    {
        for (var i = 0; i < Armies.Length; i++)
        {
            var army = Armies[i];
            Require(
                army?.Relations?.Length == Armies.Length,
                $"Army {i} needs a relation with each of the {Armies.Length} armies.");
            Require(
                army!.HomeCastle is null
                    || Locations.Any(location => location.Id == army.HomeCastle && location.Kind == LocationKind.Castle),
                $"The home of army {i} is location {army.HomeCastle}, which is not a castle.");
        }

        for (var i = 0; i < Armies.Length; i++)
        {
            for (var j = 0; j < Armies.Length; j++)
            {
                Require(
                    Armies[i].Relations[j] == Armies[j].Relations[i],
                    $"Armies {i} and {j} do not agree on their relation.");
                Require(
                    Armies[i].Relations[j] == Allegiance.Own == (i == j),
                    $"Only an army itself is its own, not {i} and {j}.");
            }
        }
    }

    private void RequireOnMap(int x, int y, string name) => Require(
        x >= 0 && x < MapWidth && y >= 0 && y < MapHeight,
        $"{name} is at ({x}, {y}), off the {MapWidth}x{MapHeight} map.");

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }
}

/// <summary>What an army is to another. It decides who can fight and the color of each unit.</summary>
public enum Allegiance
{
    Own,
    Enemy,
    Allied,
    Neutral,
}

public enum LocationKind
{
    Castle,
    Village,
}

/// <param name="JapaneseName">Null if the original gives it none.</param>
/// <param name="HomeCastle">The number of a location, if it has one.</param>
/// <param name="Relations">With each army, by its number.</param>
/// <param name="EnglishName">Only known with the English ROM.</param>
public sealed record ArmyData(string? JapaneseName, int? HomeCastle, Allegiance[] Relations, string? EnglishName = null);

/// <param name="JapaneseName">Null for villages.</param>
/// <param name="X">Of its tile. A castle's is where a unit stands to guard it, and a village's is where it enters.</param>
/// <param name="Gold">What a village starts with. Whoever visits it gets it, and the enemies that raid it take it little by little.</param>
/// <param name="Damage">
/// How the map changes. For a village, with each raid, and the last one leaves it destroyed. For a castle, when it is
/// destroyed. Required in extracted chapters.
/// </param>
/// <param name="Closed">How the map changes when someone visits a village. Null for castles.</param>
/// <param name="Services">What the town of a castle offers. Null for villages.</param>
/// <param name="Banner">Null for villages. Required for castles in extracted chapters.</param>
/// <param name="TownSong">The number of the song of its town. Null for villages. Required for castles in extracted chapters.</param>
/// <param name="EnglishName">Null for villages. For castles, only known with the English ROM.</param>
public sealed record LocationData(
    int Id,
    LocationKind Kind,
    string? JapaneseName,
    int X,
    int Y,
    int Gold = 0,
    TileChange[]? Damage = null,
    TileChange? Closed = null,
    TownService[]? Services = null,
    CastleBanner? Banner = null,
    int? TownSong = null,
    string? EnglishName = null)
{
    /// <summary>What a raid takes from a village.</summary>
    public const int GoldPerRaid = 500;

    /// <summary>Returns how many raids it takes to leave a village without some gold.</summary>
    public int RaidsFor(int gold) => (gold + GoldPerRaid - 1) / GoldPerRaid;
}

/// <summary>A unit and the tile it takes.</summary>
/// <param name="Ai">Which of its army's plans it follows, as a raw number. Null if the original gives none.</param>
/// <param name="Formation">The raw slot. Null represents $FF in a group or an absent field for an individual arrival.</param>
public sealed record UnitPlacement(int CharacterId, int X, int Y, int Army, bool IsLeader, int? Ai, int? Formation);
