using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Game.Play;

/// <summary>What the game calls things. In Japanese if the extractor did not have the English ROM.</summary>
public static class Names
{
    // Their files call them this way. The titles of the original are not extracted yet.
    private static readonly Dictionary<string, string> Chapters = new() { ["prologue"] = "Prologue" };

    /// <summary>Whether this version of the game has a chapter.</summary>
    /// <param name="chapter">The name that its files have.</param>
    public static bool HasChapter(string chapter) => Chapters.ContainsKey(chapter);

    /// <summary>Returns the files' name if the game does not have the chapter.</summary>
    public static string OfChapter(string chapter) => Chapters.GetValueOrDefault(chapter, chapter);

    public static string Of(BattleUnit unit) => Of(unit.Character);

    public static string Of(CharacterData character) => character.EnglishName ?? character.JapaneseName;

    /// <summary>What to call somebody who only talks and has no name in the original, or null if this version of the game does not know the portrait.</summary>
    public static string? OfPortrait(int portrait) => portrait switch
    {
        634 => "Messenger",
        >= 683 and <= 686 => "Villager",
        _ => null,
    };

    public static string Of(ClassData unitClass) => unitClass.EnglishName ?? unitClass.JapaneseName;

    public static string Of(ItemData item) => item.EnglishName ?? item.JapaneseName;

    /// <summary>Null if the original gives the army no name.</summary>
    public static string? Of(ArmyData army) => army.EnglishName ?? army.JapaneseName;

    public static string Of(TerrainInfo terrain) => terrain.EnglishName ?? terrain.JapaneseName;

    /// <summary>Null for a village, which has no name.</summary>
    public static string? Of(LocationData place) => place.EnglishName ?? place.JapaneseName;

    /// <summary>What an item does. Null if the original says nothing.</summary>
    public static string? DescriptionOf(ItemData item) => item.EnglishDescription ?? item.JapaneseDescription;
}
