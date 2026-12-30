using Fe4.Core.Battle;
using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Map;

/// <summary>A unit on the map, standing on its tile or walking.</summary>
public partial class MapUnit : Node2D
{
    // The upper half of a tall sprite covers every other unit, whatever their order.
    private const int UpperHalfZ = 1;

    private readonly List<Sprite2D> _parts = [];
    private readonly MapUnitLook _look = null!;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private MapUnit() => Unit = null!;

    public MapUnit(BattleUnit unit, MapUnitLook look)
    {
        _look = look;
        var parts = look.IsTall ? 2 : 1;
        for (var i = 0; i < parts; i++)
        {
            var part = new Sprite2D
            {
                Texture = look.Picture,
                Centered = false,
                RegionEnabled = true,
                ZIndex = look.IsTall && i == 0 ? UpperHalfZ : 0,
            };
            _parts.Add(part);
            AddChild(part);
        }

        ShowCell(0, 0, Vector2.Zero);
        Unit = unit;
        Update(unit);
    }

    /// <summary>As the map shows it, which may be a while behind the battle.</summary>
    public BattleUnit Unit { get; private set; }

    /// <summary>The tile where it is drawn. A unit that has moved but not acted yet is not on it for the rules.</summary>
    public Vector2I Tile { get; private set; }

    public bool IsWalking { get; private set; }

    /// <summary>Whether it has the colors of those asleep and of the player's that have acted.</summary>
    public bool IsGray { get; private set; }

    /// <summary>Whether its head goes over the tile above.</summary>
    public bool IsTall => _look.IsTall;

    /// <summary>Puts it as the battle has it.</summary>
    public void Update(BattleUnit unit)
    {
        Unit = unit;
        IsGray = unit.Status == UnitStatus.Sleep || (unit.Army == ChapterData.PlayerArmy && unit.HasActed);
        foreach (var part in _parts)
        {
            part.Material = IsGray ? _look.Gray : _look.Colors;
        }

        PlaceAt(new Vector2I(unit.Position.X, unit.Position.Y));
    }

    /// <summary>Stands on a tile.</summary>
    public void PlaceAt(Vector2I tile)
    {
        Tile = tile;
        Position = tile * MapFrame.TileSize;
        IsWalking = false;
    }

    /// <param name="position">In pixels of the map.</param>
    /// <param name="facing">0 for left, 1 for right, 2 for up and 3 for down.</param>
    /// <param name="frame">A column of the row with the unit walking.</param>
    public void WalkAt(Vector2 position, int facing, int frame)
    {
        IsWalking = true;
        Position = position;
        var offset = _look.WalkOffsets is { } offsets
            ? new Vector2(offsets.X[facing][frame], offsets.Y[facing][frame])
            : Vector2.Zero;
        ShowCell(frame, 1 + facing, offset);
    }

    /// <summary>Does nothing if it is walking.</summary>
    /// <param name="frame">A column of the row with the unit standing.</param>
    public void ShowFrame(int frame)
    {
        if (!IsWalking)
        {
            ShowCell(frame, 0, Vector2.Zero);
        }
    }

    private void ShowCell(int column, int row, Vector2 offset)
    {
        var cell = _look.Cell;
        var size = new Vector2(cell.Size, cell.Size / _parts.Count);
        for (var i = 0; i < _parts.Count; i++)
        {
            _parts[i].Position = new Vector2(cell.X, cell.Y + i * size.Y) + offset;
            _parts[i].RegionRect = new Rect2(column * cell.Size, row * cell.Size + i * size.Y, size);
        }
    }
}

/// <summary>What is needed to draw a unit.</summary>
/// <param name="Picture">Of its sprite, with the player's colors.</param>
/// <param name="Colors">Puts those of its side.</param>
/// <param name="Gray">Puts those of who cannot act.</param>
public sealed record MapUnitLook(
    MapSpriteCell Cell, bool IsTall, Texture2D Picture, Material Colors, Material Gray, MapSpriteWalkOffsets? WalkOffsets);
