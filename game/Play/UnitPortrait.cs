using Fe4.Game.Map;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Play;

/// <summary>The face of a unit, or the card of its class.</summary>
public partial class UnitPortrait : PixelOrnament
{
    private static readonly Vector2I PortraitSize = new(48, 64);

    // In units of the interface.
    private const float MostHeight = 240;

    private readonly string _path = "";

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private UnitPortrait()
    {
    }

    private UnitPortrait(string path)
        : base(PortraitSize) => _path = path;

    public static string FolderOf(string dataFolder) => Path.Combine(dataFolder, "unit-portraits");

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if they are not usable.</summary>
    public static void CheckPictures(string folder)
    {
        foreach (var path in Directory.GetFiles(folder, "*.png"))
        {
            using var picture = PictureFile.LoadImage(path, PortraitSize);
        }
    }

    /// <param name="folder">With one picture for each character.</param>
    /// <returns>Null if it has none.</returns>
    public static UnitPortrait? Of(int characterId, string folder)
    {
        var path = Path.Combine(folder, $"{characterId}.png");
        return File.Exists(path) ? new UnitPortrait(path) : null;
    }

    protected override IEnumerable<ImageTexture> Load(ScreenPictures pictures) => [PictureFile.Load(_path, PortraitSize)];

    // In a small window its pixels take more of the interface. The header grows with it, but only while all the rest of the sheet fits.
    protected override int? PixelScale =>
        PortraitSize.Y * PixelGrid.UnitOf(this) <= MostHeight ? null : Math.Max(1, Mathf.FloorToInt(MostHeight / (PortraitSize.Y * PixelGrid.UnitOf(this, 1))));

    protected override void DrawOn(PixelGrid grid) => grid.Draw(this, Textures[0], new Rect2(Vector2.Zero, PortraitSize));
}
