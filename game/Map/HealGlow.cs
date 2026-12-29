using Godot;

namespace Fe4.Game.Map;

/// <summary>A green light with sparks that rise, over a unit that a staff heals. The original shows it in a scene of its own.</summary>
public partial class HealGlow : Node2D
{
    private const int LightSize = 32;
    private const int Rise = 14;
    private const float BrightestAt = 0.35f;

    private static readonly Color Light = new(0.3f, 1, 0.45f);
    private static readonly Color Spark = new(0.8f, 1, 0.8f);

    // In pixels from the corner of the tile, and how late each one starts, out of 1.
    private static readonly (int X, int Y, float Delay)[] Sparks =
        [(1, 13, 0), (12, 15, 0.1f), (6, 10, 0.2f), (15, 9, 0.3f), (3, 6, 0.35f), (10, 12, 0.45f)];

    private readonly GradientTexture2D _light = new()
    {
        Width = LightSize,
        Height = LightSize,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1, 0.5f),
    };

    private float _progress;

    public HealGlow()
    {
        // Over any unit, even the upper half of a tall one.
        ZIndex = 2;
        // As in MapView, C# lets go of what Godot already keeps, so that its collector does not free it in another thread.
        using var gradient = new Gradient { Colors = [Colors.White, new Color(1, 1, 1, 0)], Offsets = [0, 1] };
        _light.Gradient = gradient;
        using var material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        Material = material;
    }

    // Only C# has this one.
    public override void _ExitTree() => _light.Dispose();

    /// <param name="progress">From 0, when it starts, to 1, when nothing is left of it.</param>
    public void ShowAt(float progress)
    {
        _progress = progress;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var strength = _progress < BrightestAt ? _progress / BrightestAt : (1 - _progress) / (1 - BrightestAt);
        var corner = (MapFrame.TileSize - LightSize) / 2;
        DrawTexture(_light, new Vector2(corner, corner), new Color(Light, strength));
        foreach (var (x, y, delay) in Sparks)
        {
            var own = (_progress - delay) / (1 - delay);
            if (own > 0)
            {
                // On whole pixels of the map, as the sprites.
                DrawRect(new Rect2(x, y - (int)(own * Rise), 1, 2), new Color(Spark, 1 - own));
            }
        }
    }
}
