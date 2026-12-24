using Fe4.Core.Data;
using Fe4.Core.Rules;
using Godot;

namespace Fe4.Game.Map;

/// <summary>A unit on the map, standing on its tile.</summary>
public partial class MapUnit : Node2D
{
    // The upper half of a tall sprite covers every other unit, whatever their order.
    private const int UpperHalfZ = 1;

    private readonly List<Sprite2D> _parts = [];
    private readonly int _frameSize;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private MapUnit()
    {
        Character = null!;
        Class = null!;
    }

    /// <param name="picture">Of its sprite, with the player's colors.</param>
    /// <param name="colors">Puts those of its side.</param>
    public MapUnit(
        Vector2I tile,
        CharacterData character,
        ClassData unitClass,
        MapSpriteCell cell,
        bool isTall,
        Texture2D picture,
        Material colors)
    {
        Tile = tile;
        Character = character;
        Class = unitClass;
        MaxHp = UnitStats.MaxHp(character, unitClass);
        Hp = MaxHp;
        Position = tile * MapFrame.TileSize;

        _frameSize = cell.Size;
        var parts = isTall ? 2 : 1;
        var size = new Vector2(cell.Size, cell.Size / parts);
        for (var i = 0; i < parts; i++)
        {
            var part = new Sprite2D
            {
                Texture = picture,
                Material = colors,
                Centered = false,
                Position = new Vector2(cell.X, cell.Y + i * size.Y),
                RegionEnabled = true,
                RegionRect = new Rect2(0, i * size.Y, size),
                ZIndex = isTall && i == 0 ? UpperHalfZ : 0,
            };
            _parts.Add(part);
            AddChild(part);
        }
    }

    public Vector2I Tile { get; }

    public CharacterData Character { get; }

    public ClassData Class { get; }

    public int Hp { get; }

    public int MaxHp { get; }

    /// <param name="frame">A column of the row with the unit standing.</param>
    public void ShowFrame(int frame)
    {
        foreach (var part in _parts)
        {
            part.RegionRect = part.RegionRect with { Position = new Vector2(frame * _frameSize, part.RegionRect.Position.Y) };
        }
    }
}
