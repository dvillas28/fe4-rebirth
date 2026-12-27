using Fe4.Core.Battle;
using Fe4.Core.Rules;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Map;

/// <summary>Tells who is under the cursor. It stays on the other side of the screen.</summary>
public partial class UnitPanel : PanelContainer
{
    private const int DistanceToEdge = 16;

    private MapUnits _units = null!;
    private MapCursor _cursor = null!;
    private MapCamera _camera = null!;
    private BattleUnit? _shown;

    /// <summary>Hidden while something else needs the screen.</summary>
    public bool IsHeld { get; set; }

    public void Start(MapUnits units, MapCursor cursor, MapCamera camera)
    {
        _units = units;
        _cursor = cursor;
        _camera = camera;
    }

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

        if (unit != _shown)
        {
            Write(unit);
            _shown = unit;
        }

        var corner = _camera.Frame.IsOnLeft(_cursor.Tile.X) ? LayoutPreset.BottomRight : LayoutPreset.BottomLeft;
        SetAnchorsAndOffsetsPreset(corner, LayoutPresetMode.Minsize, DistanceToEdge);
    }

    private void Write(BattleUnit unit)
    {
        SetLine("Name", Names.Of(unit));
        SetLine("Class", Names.Of(unit.Class));
        SetLine("Numbers/Level", $"Lv {unit.Level}");
        SetLine("Numbers/Hp", $"HP {unit.Hp}/{UnitStats.MaxHp(unit)}");
    }

    private void SetLine(string line, string text) => GetNode<Label>($"Margin/Lines/{line}").SetGameText(text);
}
