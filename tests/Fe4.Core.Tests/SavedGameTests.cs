using System.Reflection;
using System.Text;
using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules.Ai;
using Fe4.Core.Saves;

namespace Fe4.Core.Tests;

/// <summary>Saves a battle where nothing has its default value, in a folder of its own.</summary>
public sealed class SavedGameTests : IDisposable
{
    private const int Player = 0;
    private const int Foes = 1;

    private const int HomeCastle = 0;
    private const int FoesCastle = 1;
    private const int Village = 2;

    private static readonly ItemData Sword = TestData.Weapon(id: 0);
    private static readonly ItemData BrokenSword = TestData.Weapon(id: 1, durability: null);
    private static readonly ItemData Ring = TestData.Ring(statBonusId: 1);

    private static readonly GameData Data = new(
        [TestData.Character(1), TestData.Character(2), TestData.Character(3, CharacterKind.Enemy)],
        [TestData.Class(), TestData.Class((WeaponType.Sword, WeaponRank.A)) with { Id = 1 }],
        [Sword, BrokenSword, Ring]);

    private static readonly ChapterData Chapter = new(
        6,
        5,
        [
            new("味方", HomeCastle, [Allegiance.Own, Allegiance.Enemy]),
            new("敵", FoesCastle, [Allegiance.Enemy, Allegiance.Own]),
        ],
        [
            new(HomeCastle, LocationKind.Castle, "城", 1, 0),
            new(FoesCastle, LocationKind.Castle, "城", 4, 0),
            new(Village, LocationKind.Village, null, 3, 4, 5000),
        ],
        [new(1, 0, 4, Player, false, null, null)],
        []);

    /// <summary>Each tile number has its own terrain.</summary>
    private static readonly MapData Map = new(
        6,
        5,
        Rows(1),
        Rows(0),
        [.. Enumerable.Range(0, MapData.TileCount).Select(tile => tile % TerrainData.TerrainCount)],
        new TileAnimation(1, 1, []));

    private static readonly AiMemory Memory = new([3, 0, 4], 12);

    /// <summary>What a unit cannot have when the game can be saved.</summary>
    private static readonly string[] NeverSaved =
        [nameof(BattleUnit.CantoMovement), nameof(BattleUnit.MustLeaveGate), nameof(BattleUnit.VisitedCastle)];

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("fe4-saves-");

    private string SavePath => Path.Combine(_folder.FullName, "slot-1.json");

    public void Dispose() => _folder.Delete(recursive: true);

    /// <summary>A new property fails here until it is saved.</summary>
    [Fact]
    public void KeepsAllThatAUnitHas()
    {
        var unit = FullUnit();
        var plain = new BattleUnit
        {
            Id = 0,
            Character = unit.Character,
            Class = Data.Classes[0],
            Level = 0,
            Hp = 0,
            Army = 0,
            Position = default,
        };

        var loaded = SaveAndLoad(FullState()).State.Unit(unit.Id);

        Assert.Equal(1, loaded.Character.Id);
        foreach (var property in PropertiesOf<BattleUnit>().Where(property => !NeverSaved.Contains(property.Name)))
        {
            Assert.True(
                property.Name is nameof(BattleUnit.Character) or nameof(BattleUnit.HasActed) or nameof(BattleUnit.Army)
                    || !Same(property, plain, unit),
                $"The test needs a value for {property.Name}.");
            Assert.True(Same(property, unit, loaded), $"{property.Name} is not as it was.");
        }
    }

    [Fact]
    public void KeepsAllThatABattleHas()
    {
        var start = new BattleState(BattleMap.From(Map), Chapter.Armies, [], Chapter.Locations);
        var state = FullState();

        var loaded = SaveAndLoad(state).State;

        // The map is apart, and the rest come from the chapter or are always the same in a saved game.
        string[] apart =
        [
            nameof(BattleState.Map),
            nameof(BattleState.Armies),
            nameof(BattleState.Locations),
            nameof(BattleState.ActiveArmy),
            nameof(BattleState.Outcome),
        ];
        foreach (var property in PropertiesOf<BattleState>().Where(property => !apart.Contains(property.Name)))
        {
            Assert.False(Same(property, start, state), $"The test needs a value for {property.Name}.");
            // The units are compared one by one.
            if (property.Name is not (nameof(BattleState.Units) or nameof(BattleState.UnitsInside) or nameof(BattleState.AllUnits)))
            {
                Assert.True(Same(property, state, loaded), $"{property.Name} is not as it was.");
            }
        }

        Assert.Equal((Player, BattleOutcome.Undecided), (loaded.ActiveArmy, loaded.Outcome));
        Assert.Equal(state.Units.Select(unit => unit.Id), loaded.Units.Select(unit => unit.Id));
        Assert.Equal(state.UnitsInside.Select(unit => unit.Id), loaded.UnitsInside.Select(unit => unit.Id));
        Assert.Equal([5, 9], loaded.Map.ReplacedTiles.Values.Order());
        Assert.Equal((5, 9, 1), (
            loaded.Map.TerrainAt(new Tile(2, 3)), loaded.Map.TerrainAt(new Tile(2, 4)), loaded.Map.TerrainAt(new Tile(0, 0))));
    }

    [Fact]
    public void WrappedFormationRowsSurviveSavingAndLoading()
    {
        var memory = new AiMemory([253, 254, 255, 0], 0);
        SaveFile.Write(SavePath, Save(FullState()) with { Ai = memory });
        var resumed = SaveFile.Read(SavePath).Resume(Data, Chapter, Map);
        Assert.Equal(memory.DestinationRows, resumed.Ai.DestinationRows);
    }

    [Fact]
    public void KeepsTheLuckAndWhatTheEnemiesRemember()
    {
        var luck = RandomNumbers.AtPowerOn();
        for (var i = 0; i < 70; i++)
        {
            luck.Next();
        }

        SaveFile.Write(SavePath, SavedGame.Of("prologue", FullState(), luck.State, Memory));
        var saved = SaveFile.Read(SavePath);
        var resumed = saved.Resume(Data, Chapter, Map);

        Assert.Equal(("prologue", 7), (saved.Chapter, saved.Turn));
        var other = new RandomNumbers(resumed.Luck);
        Assert.Equal(Enumerable.Range(0, 120).Select(_ => luck.Next()), Enumerable.Range(0, 120).Select(_ => other.Next()));
        Assert.Equal((12, "3 0 4"), (resumed.Ai.AttackTerrain, string.Join(' ', resumed.Ai.DestinationRows)));
    }

    [Fact]
    public void OnlySavesBeforeAnyoneActsInThePlayersPhase()
    {
        var state = FullState();
        var unit = state.Unit(0);
        var foe = state.Unit(4);
        BattleState[] others =
        [
            state.WithPhase(0, Player),
            state.WithPhase(1000, Player),
            state.WithPhase(7, Foes),
            state.WithOutcome(BattleOutcome.Won),
            state.With(unit with { HasActed = true }),
            state.With(unit with { CantoMovement = 0 }),
            state.With(unit with { MustLeaveGate = true }),
            state.With(unit with { VisitedCastle = FoesCastle }),
        ];

        Assert.True(state.CanSave);
        Assert.True(foe.HasActed);
        Assert.All(others, other =>
        {
            Assert.False(other.CanSave);
            Assert.Throws<InvalidOperationException>(() => Save(other));
        });
    }

    [Fact]
    public void RejectsADamagedFile()
    {
        SaveFile.Write(SavePath, Save(FullState()));
        var whole = File.ReadAllBytes(SavePath);
        var text = Encoding.UTF8.GetString(whole);
        var changed = whole.ToArray();
        changed[text.IndexOf("\"gold\":", StringComparison.Ordinal) + 8] ^= 1;
        byte[][] damaged =
        [
            [],
            new byte[whole.Length],
            whole[..(whole.Length / 2)],
            whole[..^3],
            changed,
            Encoding.UTF8.GetBytes(text.Replace("\"sha256\"", "\"sha\"")),
            Encoding.UTF8.GetBytes(text.Replace("\"version\": 1", "\"version\": \"1\"")),
        ];

        Assert.All(damaged, bytes =>
        {
            File.WriteAllBytes(SavePath, bytes);
            var error = Assert.Throws<InvalidDataException>(() => SaveFile.Read(SavePath));
            Assert.Contains("slot-1.json is damaged", error.Message);
        });
    }

    /// <summary>One bit at a time, wherever it is.</summary>
    [Fact]
    public void NoChangeInTheGameGoesUnnoticed()
    {
        SaveFile.Write(SavePath, Save(FullState()));
        var whole = File.ReadAllBytes(SavePath);
        for (var i = 0; i < whole.Length; i++)
        {
            var changed = whole.ToArray();
            changed[i] ^= 4;
            // The end of the lines and the spaces of the header do not matter, but what is read has to be the same.
            File.WriteAllBytes(SavePath, changed);
            try
            {
                var read = SaveFile.Read(SavePath);
                SaveFile.Write(SavePath, read);
                Assert.Equal(whole, File.ReadAllBytes(SavePath));
            }
            catch (InvalidDataException)
            {
            }
        }
    }

    [Theory]
    [InlineData(2, "a newer version")]
    [InlineData(0, "the older version")]
    public void RejectsAnotherVersionEvenIfItsGameIsDifferent(int version, string advice)
    {
        File.WriteAllText(SavePath, $$"""{ "format": "fe4-remake-save", "version": {{version}}, "other": [] }""");

        var error = Assert.Throws<InvalidDataException>(() => SaveFile.Read(SavePath));

        Assert.Contains($"has the version {version} of the saved games", error.Message);
        Assert.Contains(advice, error.Message);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{ "format": "other", "version": 1 }""")]
    public void RejectsWhatIsNotASavedGame(string text)
    {
        File.WriteAllText(SavePath, text);

        Assert.Contains("is not a saved game", Assert.Throws<InvalidDataException>(() => SaveFile.Read(SavePath)).Message);
    }

    [Fact]
    public void RejectsAGameThatDoesNotFitTheData()
    {
        var saved = Save(FullState());
        (string Problem, SavedGame Game)[] cases =
        [
            ("There is no item 99", saved with { SecondhandStock = [new SavedItem { Item = 99, Kills = 0 }] }),
            ("There is no character 99", saved with { Units = [saved.Units[0] with { Character = 99 }] }),
            ("off the 6x5 map", saved with { Units = [saved.Units[0] with { X = 6 }] }),
            ("(6, 0) is off", saved with { ReplacedTiles = [new SavedTile(6, 0, 1)] }),
            ("a tile that does not exist", saved with { ReplacedTiles = [new SavedTile(0, 0, 1024)] }),
            ("no item in place 5", saved with { Units = [saved.Units[0] with { EquippedSlot = 5 }] }),
            ("inside castle 2", saved with { Units = [saved.Units[0] with { InsideCastle = Village }] }),
            ("The next unit", saved with { NextUnitId = 1 }),
            ("55", saved with { LuckTable = [1] }),
            ("remember", saved with { Ai = new AiMemory([256], 0) }),
            ("villages", saved with { GoldLeft = [] }),
            ("The turn 1000", saved with { Turn = 1000 }),
            ("The turn 0", saved with { Turn = 0 }),
            ("an army or a status", saved with { Units = [saved.Units[0] with { Army = 2 }] }),
            ("an army or a status", saved with { Units = [saved.Units[0] with { Status = (UnitStatus)99 }] }),
            ("a group of an army", saved with { LeaderlessGroups = [new SavedGroup(2, 6)] }),
            ("an owner", saved with { CastleOwners = new() { [HomeCastle] = 2 } }),
        ];

        Assert.All(cases, wrong =>
        {
            var error = Assert.Throws<InvalidDataException>(() => wrong.Game.Resume(Data, Chapter, Map));
            Assert.Contains(wrong.Problem, error.Message);
            Assert.Contains("chapter \"prologue\"", error.Message);
        });
    }

    [Fact]
    public void ASaveThatStopsHalfwayLeavesThePreviousOne()
    {
        SaveFile.Write(SavePath, Save(FullState()));
        var before = File.ReadAllBytes(SavePath);

        // As the game leaves it if it closes while it writes.
        var unfinished = Path.Combine(_folder.FullName, "0123456789abcdef0123456789abcdef.tmp");
        File.WriteAllBytes(unfinished, before[..100]);
        Assert.Equal(7, SaveFile.Read(SavePath).Turn);

        SaveFile.Write(SavePath, Save(FullState().WithPhase(8, Player)));
        Assert.Equal(8, SaveFile.Read(SavePath).Turn);

        // It fails when it is about to replace what is there, which is a folder, and leaves nothing behind.
        File.Delete(unfinished);
        var folder = Path.Combine(_folder.FullName, "folder");
        Directory.CreateDirectory(folder);
        Assert.ThrowsAny<Exception>(() => SaveFile.Write(folder, Save(FullState())));
        Assert.Equal(["slot-1.json"], _folder.GetFiles().Select(file => file.Name));
    }

    [Fact]
    public void SavingLeavesTheOtherFilesAlone()
    {
        var other = SavePath + ".tmp";
        SaveFile.Write(other, Save(FullState()));

        SaveFile.Write(SavePath, Save(FullState().WithPhase(8, Player)));

        Assert.Equal((7, 8), (SaveFile.Read(other).Turn, SaveFile.Read(SavePath).Turn));
    }

    [Fact]
    public void SavesWithTheLongestNameThatASystemAllows()
    {
        var path = Path.Combine(_folder.FullName, new string('a', 250) + ".json");

        SaveFile.Write(path, Save(FullState()));

        Assert.Equal(7, SaveFile.Read(path).Turn);
    }

    [Fact]
    public void RejectsAMapOfAnotherSize()
    {
        var error = Assert.Throws<InvalidDataException>(() => Save(FullState()).Resume(Data, Chapter with { MapWidth = 7 }, Map));

        Assert.Contains("needs a 7x5 map", error.Message);
    }

    [Fact]
    public void RejectsABattleWithoutUnitsOfThePlayer()
    {
        var saved = Save(FullState());
        var foes = saved with { Units = [.. saved.Units.Where(unit => unit.Army != Player)] };

        Assert.NotEmpty(foes.Units);
        var error = Assert.Throws<InvalidDataException>(() => foes.Resume(Data, Chapter, Map));
        Assert.Contains("The player has no units", error.Message);
    }

    /// <summary>With a valid checksum, so the file itself is read.</summary>
    [Fact]
    public void RejectsListsWithAnEmptyPlace()
    {
        var saved = Save(FullState());
        var unit = saved.Units[0];
        SavedGame[] cases =
        [
            saved with { Units = [null!] },
            saved with { Units = [unit with { Inventory = [null!] }] },
            saved with { Units = [unit with { StoredItems = [null!] }] },
            saved with { SecondhandStock = [null!] },
            saved with { ReplacedTiles = [null!] },
            saved with { LeaderlessGroups = [null!] },
        ];

        Assert.All(cases, game =>
        {
            SaveFile.Write(SavePath, game);
            var error = Assert.Throws<InvalidDataException>(() => SaveFile.Read(SavePath).Resume(Data, Chapter, Map));
            Assert.Contains("an empty place", error.Message);
        });
    }

    [Fact]
    public void RestoresAnImplicitGroupSlotOnlyForStartingUnits()
    {
        var chapter = Chapter with { StartingUnits = [new(2, 0, 4, Player, false, 6, null)] };
        var state = FullState();
        var old = Save(state.WithAllUnits(state.AllUnits.Select(unit => unit with { Formation = null })));
        var resumed = old.Resume(Data, chapter, Map).State;
        Assert.Equal(31, resumed.Unit(0).Formation);
        Assert.Null(resumed.Unit(2).Formation);
        Assert.Equal(7, Save(state).Resume(Data, chapter, Map).State.Unit(0).Formation);
    }

    private ResumedGame SaveAndLoad(BattleState state)
    {
        SaveFile.Write(SavePath, Save(state));
        return SaveFile.Read(SavePath).Resume(Data, Chapter, Map);
    }

    private static SavedGame Save(BattleState state) => SavedGame.Of("prologue", state, RandomNumbers.AtPowerOn().State, Memory);

    private static BattleUnit FullUnit() => new()
    {
        Id = 2,
        Character = Data.Characters[0],
        Class = Data.Classes[1],
        Level = 3,
        Experience = 99,
        PersonalStats = new Stats(1, 2, 3, 4, 5, 6, 7, 8),
        Hp = 9,
        Army = Player,
        Position = new Tile(1, 2),
        InsideCastle = HomeCastle,
        Inventory = [new(Ring, null, Number: 4), new(BrokenSword, 0, Kills: 60, Unbroken: Sword, Number: 5)],
        StoredItems = [new(Sword, 12, Kills: 3, Number: 6)],
        EquippedSlot = 1,
        IsMiracleReady = true,
        Wins = 11,
        Gold = 12345,
        Status = UnitStatus.Silence,
        StatusTurnsLeft = 2,
        IsLeader = true,
        Ai = 6,
        Formation = 7,
        LoverId = 2,
        TalkTargetId = 3,
    };

    /// <summary>The last who joined left, so the next one does not get its number.</summary>
    private static BattleState FullState()
    {
        var outside = FullUnit() with { Id = 0, Character = Data.Characters[1], InsideCastle = null, Position = new Tile(0, 4) };
        var foe = new BattleUnit
        {
            Id = 4,
            Character = Data.Characters[2],
            Class = Data.Classes[0],
            Level = 1,
            Hp = 5,
            Army = Foes,
            Position = new Tile(5, 4),
            HasActed = true,
        };
        var gone = foe with { Id = 8, Position = new Tile(5, 3) };
        return new BattleState(
                BattleMap.From(Map), Chapter.Armies, [outside, FullUnit(), foe, gone], Chapter.Locations, openAreas: 5, turn: 7)
            .WithUnits([outside, foe])
            .WithTiles(new TileChange(1, 3, [[null, 3], [null, 9]]))
            .WithTiles(new TileChange(2, 3, [[5]]))
            .WithCastleOwner(FoesCastle, Player)
            .WithTakenDrop(33)
            .WithGoldLeft(Village, 1500)
            .WithDestroyed(FoesCastle)
            .WithClosedVillage(Village)
            .WithSecondhandStock([new(Sword, 1, Kills: 2, Number: 9)])
            .WithPastEvent(20)
            .WithPastEvent(3)
            .WithLastingEvent(41)
            .WithLeaderlessGroup(Foes, 6);
    }

    private static int[][] Rows(int value) => [.. Enumerable.Range(0, 5).Select(_ => Enumerable.Repeat(value, 6).ToArray())];

    private static IEnumerable<PropertyInfo> PropertiesOf<T>() => typeof(T).GetProperties().Where(
        property => property.Name is not (nameof(BattleUnit.EquippedWeapon) or nameof(BattleState.CanSave)));

    private static bool Same(PropertyInfo property, object one, object other)
    {
        var (first, second) = (property.GetValue(one), property.GetValue(other));
        try
        {
            Assert.Equal(first, second);
            return true;
        }
        catch (Xunit.Sdk.EqualException)
        {
            return false;
        }
    }
}
