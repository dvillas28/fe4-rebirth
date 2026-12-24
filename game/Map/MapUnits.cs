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

    private readonly Dictionary<Vector2I, MapUnit> _units = [];
    private FrameSequence _standing = null!;
    private double _ticks;

    /// <summary>Which of the standing frames is on screen.</summary>
    public int Frame { get; private set; }

    public MapUnit? At(Vector2I tile) => _units.GetValueOrDefault(tile);

    /// <summary>Puts the units that start a chapter, in place of any others.</summary>
    /// <remarks>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</remarks>
    public void Show(ChapterData chapter, GameData data, MapSpriteData sprites, string spriteFolder)
    {
        Clear();
        _standing = sprites.Standing;
        var characters = data.Characters.ToDictionary(character => character.Id);
        var classes = data.Classes.ToDictionary(unitClass => unitClass.Id);
        var pictures = new Dictionary<string, Texture2D>();
        var colors = Enum.GetValues<Allegiance>().ToDictionary(side => side, side => SideColors(sprites.Colors, side));

        // Among equals, the one that came first is in front, and Godot draws the last one in front.
        foreach (var placement in chapter.StartingUnits.Reverse())
        {
            if (!characters.TryGetValue(placement.CharacterId, out var character)
                || !classes.TryGetValue(character.ClassId, out var unitClass)
                || unitClass.Id >= sprites.Classes.Length)
            {
                throw new InvalidDataException($"The data of character {placement.CharacterId} or its class is missing.");
            }

            var sprite = sprites.SpriteOf(unitClass.Id, character.Gender, character.Id);
            if (!sprite.HasStandingFrames)
            {
                throw new InvalidDataException($"The sprite {sprite.Name} of character {character.Id} cannot stand.");
            }

            var cell = sprite.IsTall ? sprites.Tall : sprites.Short;
            if (!pictures.TryGetValue(sprite.Name, out var picture))
            {
                picture = PictureFile.Load(
                    Path.Combine(spriteFolder, $"{sprite.Name}.png"),
                    new Vector2I(MapSpriteData.Columns, MapSpriteData.Rows) * cell.Size);
                pictures.Add(sprite.Name, picture);
            }

            var unit = new MapUnit(
                new Vector2I(placement.X, placement.Y),
                character,
                unitClass,
                cell,
                sprite.IsTall,
                picture,
                colors[chapter.SideOf(placement)]);
            _units.Add(unit.Tile, unit);
            AddChild(unit);
        }

        ShowFrame();
    }

    public override void _Process(double delta)
    {
        if (_units.Count == 0)
        {
            return;
        }

        _ticks = (_ticks + delta * TicksPerSecond) % (_standing.Frames.Length * _standing.TicksPerFrame);
        ShowFrame();
    }

    private void Clear()
    {
        foreach (var unit in _units.Values)
        {
            unit.Free();
        }

        _units.Clear();
    }

    private void ShowFrame()
    {
        Frame = _standing.Frames[(int)(_ticks / _standing.TicksPerFrame)];
        foreach (var unit in _units.Values)
        {
            unit.ShowFrame(Frame);
        }
    }

    private static ShaderMaterial SideColors(MapSpriteColors colors, Allegiance side)
    {
        var count = colors.Player.Length;
        if (count > MaxColors)
        {
            throw new InvalidDataException($"The map sprites have {count} colors, and the game can only change {MaxColors}.");
        }

        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Map/side_colors.gdshader") };
        material.SetShaderParameter("color_count", count);
        material.SetShaderParameter("player_colors", ToVectors(colors.Player));
        material.SetShaderParameter("side_colors", ToVectors(colors.Of(side)));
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
