using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Map;

/// <summary>Tells who is under the cursor, in the color of its side. It stays on the other side of the screen.</summary>
public partial class UnitPanel : GameWindow
{
    private const int MinWidth = 260;

    private readonly Label _name = Text("", WindowStyle.TitleText);
    private readonly Label _class = Text("", WindowStyle.SmallText);
    private readonly Label _level = Text("", WindowStyle.SmallText);
    private readonly Label _hp = Text("", WindowStyle.SmallText);

    private readonly Label _talk = Text("", WindowStyle.SmallText);

    private MapUnits _units = null!;
    private MapCursor _cursor = null!;
    private MapCamera _camera = null!;
    private Func<BattleUnit, Allegiance> _sideOf = null!;
    private (BattleUnit Unit, Allegiance Side, string Talk)? _shown;

    public UnitPanel()
    {
        CustomMinimumSize = new Vector2(MinWidth, 0);
        var numbers = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        numbers.AddThemeConstantOverride("separation", 24);
        numbers.AddChild(_level);
        numbers.AddChild(_hp);
        foreach (var line in new Control[] { _name, _class, numbers })
        {
            Lines.AddChild(line);
        }

        Lines.AddChild(_talk);

        // The map goes on having the mouse.
        MouseFilter = Lines.MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Hidden while something else needs the screen.</summary>
    public bool IsHeld { get; set; }

    /// <summary>Tells with whom a unit can talk, by its number in the battle. Empty if there is nobody, or while the map does not mark it.</summary>
    public Func<int, string> TalkOf { get; set; } = _ => "";

    /// <param name="sideOf">Tells the side of a unit.</param>
    public void Start(MapUnits units, MapCursor cursor, MapCamera camera, Func<BattleUnit, Allegiance> sideOf) =>
        (_units, _cursor, _camera, _sideOf) = (units, cursor, camera, sideOf);

    public override void _Process(double delta)
    {
        // The map may have failed to open.
        if (_units is null)
        {
            return;
        }

        var unit = IsHeld ? null : _units.At(_cursor.Tile)?.Unit;
        Visible = unit is not null;
        if (unit is null)
        {
            return;
        }

        var shown = (unit, _sideOf(unit), TalkOf(unit.Id));
        if (shown != _shown)
        {
            Write(unit, shown.Item3);
            SetLook(WindowLook.Unit, shown.Item2);
            _shown = shown;
        }

        var corner = _camera.Frame.IsOnLeft(_cursor.Tile.X) ? LayoutPreset.BottomRight : LayoutPreset.BottomLeft;
        SetAnchorsAndOffsetsPreset(corner, LayoutPresetMode.Minsize, EdgeDistance);
        // The strip at the bottom may not be there.
        Position -= new Vector2(0, GetViewportRect().Size.Y - this.Room().Y);
    }

    private void Write(BattleUnit unit, string talk)
    {
        _name.SetGameText(Names.Of(unit));
        _class.SetGameText(Names.Of(unit.Class));
        _level.SetGameText($"Lv {unit.Level}");
        _hp.SetGameText($"HP {unit.Hp}/{UnitStats.MaxHp(unit)}");
        _talk.SetGameText(talk);
        _talk.Visible = talk.Length > 0;
    }
}
