using Godot;

namespace Fe4.Game.Map;

/// <summary>Tells who is under the cursor. It stays on the other side of the screen.</summary>
public partial class UnitPanel : PanelContainer
{
    private const int DistanceToEdge = 16;

    private MapUnits _units = null!;
    private MapCursor _cursor = null!;
    private MapCamera _camera = null!;
    private MapUnit? _shown;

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

        var unit = _units.At(_cursor.Tile);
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

    private void Write(MapUnit unit)
    {
        var character = unit.Character;
        SetLine("Name", character.EnglishName ?? character.JapaneseName);
        SetLine("Class", unit.Class.EnglishName ?? unit.Class.JapaneseName);
        SetLine("Numbers/Level", $"Lv {character.Level}");
        SetLine("Numbers/Hp", $"HP {unit.Hp}/{unit.MaxHp}");
    }

    private void SetLine(string line, string text) => GetNode<Label>($"Margin/Lines/{line}").Text = text;
}
