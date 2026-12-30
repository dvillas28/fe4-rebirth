using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Map;

/// <summary>
/// Tells the terrain under the cursor, its avoid and whether it heals. On a castle, it has its name and the color of its owner. As in the
/// original, it is at the top of the side of the screen without the cursor.
/// </summary>
public partial class TerrainPanel : GameWindow
{
    // Enough for any name, so that it always has the same size.
    private const int Width = 240;
    private const int ValuesHeight = 30;
    private const int AvoidWidth = 62;

    private readonly Label _name = Text("", WindowStyle.LargeText);
    private readonly Label _avoid = Text("", WindowStyle.SmallText);
    private readonly HBoxContainer _values = new() { CustomMinimumSize = new Vector2(0, ValuesHeight), MouseFilter = MouseFilterEnum.Ignore };

    private BattleSession _session = null!;
    private GameSettings _settings = null!;
    private MapCursor _cursor = null!;
    private MapCamera _camera = null!;
    private PixelPicture? _recoveryIcon;
    private PixelPicture? _avoidIcon;
    private (BattleState State, Vector2I Tile)? _shown;

    public TerrainPanel()
    {
        CustomMinimumSize = new Vector2(Width, 0);
        _avoid.CustomMinimumSize = new Vector2(AvoidWidth, 0);
        _avoid.HorizontalAlignment = HorizontalAlignment.Right;
        // Everything is inside from the beginning, because a map that fails to open only frees what is in it.
        _values.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _values.AddChild(_avoid);
        Lines.AddThemeConstantOverride("separation", 0);
        Lines.AddChild(_name);
        Lines.AddChild(_values);

        // The map goes on having the mouse.
        MouseFilter = Lines.MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Hidden while something else needs the screen.</summary>
    public bool IsHeld { get; set; }

    public void Start(BattleSession session, GameSettings settings, MapCursor cursor, MapCamera camera)
    {
        (_session, _settings, _cursor, _camera) = (session, settings, cursor, camera);
        // The map can also be opened without the screens of the game, which have the pictures.
        if (this.Style() is not { } style)
        {
            return;
        }

        _recoveryIcon = new PixelPicture(style.Recovery);
        _avoidIcon = new PixelPicture(style.Avoid);
        // One at each end of the empty space, before the avoid.
        _values.AddChild(_recoveryIcon);
        _values.MoveChild(_recoveryIcon, 0);
        _values.AddChild(_avoidIcon);
        _values.MoveChild(_avoidIcon, 2);
    }

    public override void _Process(double delta)
    {
        // The map may have failed to open.
        Visible = _session is not null && !IsHeld && _settings.ShowsTerrain;
        if (!Visible)
        {
            return;
        }

        var shown = (_session!.State, _cursor.Tile);
        if (shown != _shown)
        {
            Write(_session.SummaryOf(new Tile(_cursor.Tile.X, _cursor.Tile.Y)));
            _shown = shown;
        }

        var corner = _camera.Frame.IsOnLeft(_cursor.Tile.X) ? LayoutPreset.TopRight : LayoutPreset.TopLeft;
        SetAnchorsAndOffsetsPreset(corner, LayoutPresetMode.Minsize, EdgeDistance);
    }

    private void Write(TileSummary tile)
    {
        _name.SetGameText(tile.Castle is { } castle ? Names.Of(castle)! : Names.Of(_session.TerrainOf(tile.Terrain)));
        _avoid.SetGameText(tile.Avoid is { } avoid ? $"{avoid:+0;-0;0}%" : "");
        _recoveryIcon?.Visible = tile.Heals;
        _avoidIcon?.Visible = tile.Avoid is not null;
        SetLook(WindowLook.Terrain, tile.Side);
    }
}
