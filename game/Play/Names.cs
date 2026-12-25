using Fe4.Core.Battle;
using Fe4.Core.Data;

namespace Fe4.Game.Play;

/// <summary>What the game calls things. In Japanese if the extractor did not have the English ROM.</summary>
public static class Names
{
    public static string Of(BattleUnit unit) => Of(unit.Character);

    public static string Of(CharacterData character) => character.EnglishName ?? character.JapaneseName;

    public static string Of(ClassData unitClass) => unitClass.EnglishName ?? unitClass.JapaneseName;

    public static string Of(ItemData item) => item.EnglishName ?? item.JapaneseName;
}
