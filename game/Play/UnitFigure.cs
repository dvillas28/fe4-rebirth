using Fe4.Game.Map;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>A unit as on the map, on the pixels of the screen. Its place is its tile, and the tall ones go over it.</summary>
/// <remarks>It goes down a little, so that the tall ones do not touch the frame over them.</remarks>
public partial class UnitFigure : PixelOrnament
{
    // In pixels of the original.
    private const int Down = 2;

    private readonly MapUnit _unit = null!;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private UnitFigure()
    {
    }

    public UnitFigure(MapUnit unit)
        : base(new Vector2I(MapFrame.TileSize, MapFrame.TileSize))
    {
        _unit = unit;
        unit.PlaceAt(Vector2I.Zero);
        AddChild(unit);
    }

    public override void _Draw() => _unit.Transform = PixelGrid.Of(this, new Rect2(Vector2.Zero, Size)).ToItem.TranslatedLocal(new Vector2(0, Down));
}
