using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>Some stars in a row, as the original's sheet has them.</summary>
public partial class StarRow : PixelOrnament
{
    // In pixels of the original.
    private const int Star = 11;
    private const int Gap = 1;

    public const int Height = Star;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private StarRow()
    {
    }

    public StarRow(int count)
        : base(new Vector2I(WidthOf(count), Star)) => Count = count;

    public int Count { get; }

    /// <returns>In pixels of the original.</returns>
    public static int WidthOf(int count) => count * (Star + Gap) - Gap;

    protected override IEnumerable<ImageTexture> Load(ScreenPictures pictures) =>
        [pictures.TextureOf("mark-star", new Rect2I(0, 0, Star, Star))];

    protected override void DrawOn(PixelGrid grid)
    {
        for (var i = 0; i < Count; i++)
        {
            grid.Draw(this, Textures[0], new Rect2(0, 0, Star, Star), new Vector2(i * (Star + Gap), 0));
        }
    }
}
