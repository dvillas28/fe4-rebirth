using Fe4.Core.Battle;
using Fe4.Core.Data;
using Godot;

namespace Fe4.Game.Map;

/// <summary>The units on the map, which move their sprites in step.</summary>
/// <remarks>The original changes the frames of a few sprites at a time, because the console cannot do it at once.</remarks>
public partial class MapUnits : Node2D
{
    private const double TicksPerSecond = 60;

    // As long as the lists in the shader.
    private const int MaxColors = 16;

    // Of one that is only a preview.
    private const float GhostOpacity = 0.55f;

    private readonly Dictionary<int, (MapUnit Node, MapUnitLook Look)> _units = [];
    private readonly Dictionary<string, Texture2D> _pictures = [];
    private MapSpriteData _sprites = null!;
    private string _spriteFolder = "";
    private Dictionary<Allegiance, ShaderMaterial> _colors = [];
    private ShaderMaterial _gray = null!;
    private MapUnit? _ghost;
    private double _ticks;

    /// <summary>Which of the standing frames is on screen.</summary>
    public int Frame { get; private set; }

    /// <summary>Where a unit would go, or null if nobody is being shown.</summary>
    public Vector2I? GhostTile => _ghost?.Tile;

    /// <summary>Returns the unit drawn on a tile.</summary>
    public MapUnit? At(Vector2I tile) => _units.Values.Select(unit => unit.Node).FirstOrDefault(unit => unit.Tile == tile);

    /// <summary>Returns a unit by its number in the battle.</summary>
    public MapUnit Of(int id) => _units[id].Node;

    /// <summary>Puts the units of a battle, in place of any others.</summary>
    /// <remarks>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</remarks>
    public void Show(BattleState battle, MapSpriteData sprites, string spriteFolder)
    {
        Clear();
        _pictures.Clear();
        (_sprites, _spriteFolder) = (sprites, spriteFolder);
        _colors = Enum.GetValues<Allegiance>().ToDictionary(side => side, side => ColorChange(sprites.Colors, sprites.Colors.Of(side)));
        _gray = ColorChange(sprites.Colors, sprites.Colors.Gray);
        foreach (var unit in battle.Units)
        {
            Add(unit, battle.Armies[ChapterData.PlayerArmy].Relations[unit.Army]);
        }
    }

    /// <summary>Movement modes from the short and tall sprite tables at $88C160 and $88C1A0.</summary>
    internal string? Footsteps(BattleUnit unit)
    {
        var sprite = _sprites.SpriteOf(unit.Class.Id, unit.Character.Gender, unit.Character.Id);
        var number = int.Parse(sprite.Name.AsSpan(sprite.Name.LastIndexOf('-') + 1), System.Globalization.CultureInfo.InvariantCulture);
        if (!sprite.IsTall)
        {
            return number is 5 or 8 or 10 or 16 or 29 or 34 or 37 or 38 or 39 ? "march" : "walk";
        }

        return number switch
        {
            0 or 2 or 12 or 16 or 17 or 18 or 25 or 26 or 27 => "flight",
            1 or 4 or 5 or 6 or 7 or 9 => "ride",
            3 or 8 or 10 or 11 or 13 or 14 or 15 or 19 or 20 or 28 or 29 or 30 => "gallop",
            21 or 22 or 23 or 24 => null,
            _ => throw new InvalidDataException($"Unknown walking sprite {sprite.Name}. Check the extracted sprites."),
        };
    }

    /// <summary>Whether a unit is drawn, by its number in the battle.</summary>
    public bool Has(int id) => _units.ContainsKey(id);

    /// <summary>Puts one more unit, behind the others.</summary>
    /// <remarks>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if its files are not usable.</remarks>
    /// <param name="side">What it is to the player.</param>
    public void Add(BattleUnit unit, Allegiance side)
    {
        var look = LookOf(unit, side);
        var node = new MapUnit(unit, look);
        _units.Add(unit.Id, (node, look));
        AddChild(node);
        // Among equals, the one that came first is in front, and Godot draws the last one in front.
        MoveChild(node, 0);
        node.ShowFrame(Frame);
    }

    /// <summary>Draws a unit to put it somewhere else than on the map. Whoever asks for it moves its frames.</summary>
    /// <remarks>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if its files are not usable.</remarks>
    /// <param name="side">What it is to the player.</param>
    public MapUnit PictureOf(BattleUnit unit, Allegiance side) => new(unit, LookOf(unit, side));

    private MapUnitLook LookOf(BattleUnit unit, Allegiance side)
    {
        if (unit.Class.Id >= _sprites.Classes.Length)
        {
            throw new InvalidDataException($"The sprite of class {unit.Class.Id} is missing.");
        }

        var sprite = _sprites.SpriteOf(unit.Class.Id, unit.Character.Gender, unit.Character.Id);
        if (!sprite.HasStandingFrames)
        {
            throw new InvalidDataException($"The sprite {sprite.Name} of character {unit.Character.Id} cannot stand.");
        }

        var cell = sprite.IsTall ? _sprites.Tall : _sprites.Short;
        if (!_pictures.TryGetValue(sprite.Name, out var picture))
        {
            picture = PictureFile.Load(
                Path.Combine(_spriteFolder, $"{sprite.Name}.png"),
                new Vector2I(MapSpriteData.Columns, MapSpriteData.Rows) * cell.Size);
            _pictures.Add(sprite.Name, picture);
        }

        return new MapUnitLook(
            cell, sprite.IsTall, picture, _colors[side], _gray, sprite.WalkOffsets is { } set ? _sprites.WalkOffsets[set] : null);
    }

    /// <summary>Shows that nobody has acted yet.</summary>
    public void Rest()
    {
        foreach (var (node, _) in _units.Values)
        {
            node.Update(node.Unit with { HasActed = false });
        }
    }

    /// <summary>Puts every unit as the battle has it, and takes away those that are no longer there.</summary>
    public void Update(BattleState battle)
    {
        var present = battle.Units.ToDictionary(unit => unit.Id);
        foreach (var (id, (node, _)) in _units.ToArray())
        {
            if (present.TryGetValue(id, out var unit))
            {
                node.Update(unit);
            }
            else
            {
                Remove(id);
            }
        }
    }

    public void Remove(int id)
    {
        _units[id].Node.QueueFree();
        _units.Remove(id);
    }

    /// <summary>Shows where a unit would go, on top of the unit where it is.</summary>
    public void ShowGhost(int id, Vector2I tile)
    {
        HideGhost();
        var (node, look) = _units[id];
        _ghost = new MapUnit(node.Unit, look) { Modulate = new Color(1, 1, 1, GhostOpacity) };
        _ghost.PlaceAt(tile);
        _ghost.ShowFrame(Frame);
        AddChild(_ghost);
    }

    public void HideGhost()
    {
        _ghost?.QueueFree();
        _ghost = null;
    }

    /// <param name="position">In pixels of the map.</param>
    /// <param name="step">The direction it goes in.</param>
    /// <param name="seconds">How long it has been walking.</param>
    public void Walk(int id, Vector2 position, Vector2I step, double seconds)
    {
        var facing = step.X < 0 ? 0 : step.X > 0 ? 1 : step.Y < 0 ? 2 : 3;
        Of(id).WalkAt(position, facing, WalkFrameAt(seconds * TicksPerSecond));
    }

    /// <summary>Returns which of the walking frames goes after a while.</summary>
    /// <param name="ticks">In the original's frames.</param>
    public int WalkFrameAt(double ticks) =>
        _sprites.Walking.Frames[(int)(ticks / _sprites.Walking.TicksPerFrame) % _sprites.Walking.Frames.Length];

    public override void _Process(double delta)
    {
        if (_units.Count == 0)
        {
            return;
        }

        var standing = _sprites.Standing;
        _ticks = (_ticks + delta * TicksPerSecond) % (standing.Frames.Length * standing.TicksPerFrame);
        ShowFrame();
    }

    private void Clear()
    {
        HideGhost();
        foreach (var (node, _) in _units.Values)
        {
            node.Free();
        }

        _units.Clear();
    }

    private void ShowFrame()
    {
        Frame = _sprites.Standing.Frames[(int)(_ticks / _sprites.Standing.TicksPerFrame)];
        foreach (var (node, _) in _units.Values)
        {
            node.ShowFrame(Frame);
        }

        _ghost?.ShowFrame(Frame);
    }

    /// <summary>Changes the player's colors, which the pictures have, for others.</summary>
    private static ShaderMaterial ColorChange(MapSpriteColors colors, string[] others)
    {
        var count = colors.Player.Length;
        if (count > MaxColors)
        {
            throw new InvalidDataException($"The map sprites have {count} colors, and the game can only change {MaxColors}.");
        }

        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Map/side_colors.gdshader") };
        material.SetShaderParameter("color_count", count);
        material.SetShaderParameter("player_colors", ToVectors(colors.Player));
        material.SetShaderParameter("side_colors", ToVectors(others));
        return material;
    }

    private static Vector3[] ToVectors(string[] colors)
    {
        // Godot wants the whole list.
        var vectors = new Vector3[MaxColors];
        for (var i = 0; i < colors.Length; i++)
        {
            var color = new Color(colors[i]);
            vectors[i] = new Vector3(color.R, color.G, color.B);
        }

        return vectors;
    }
}
