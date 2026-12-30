using Fe4.Core.Data;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Opening;

/// <summary>
/// What the narrator tells over the map of the continent. The map goes from side to side of the window, as tall as in the original, and the
/// rest is black. What lights up is as wide as the original's screen, which is enough: only a few pixels of its edges are missing.
/// </summary>
public partial class NarrationScreen : OpeningScreen
{
    private static readonly Vector2I PortraitSize = new(80, 64);

    private readonly NarrationTimeline _timeline = null!;
    private readonly WorldMapData _data = null!;
    private readonly string _map = "";
    private readonly LetterSheet _letters = null!;
    private NarrationPainter _painter = null!;

    /// <summary>For Godot, which needs to be able to create any node by itself.</summary>
    private NarrationScreen()
    {
    }

    /// <param name="data">Those of the narration.</param>
    /// <param name="map">The name of its picture, which has names in some language.</param>
    /// <param name="letters">Those of the language of the texts.</param>
    public NarrationScreen(NarrationTimeline narration, WorldMapData data, string map, LetterSheet letters) =>
        (_timeline, _data, _map, _letters) = (narration, data, map, letters);

    public override string? Song => GameAudio.SongOfNarration(_timeline.Song);

    public override IEnumerable<string> Effects => [GameAudio.NarrationText];

    public override bool IsOver => _timeline.IsOver;

    public override bool CanSkip => _timeline.CanSkip;

    internal NarrationTimeline Timeline => _timeline;

    /// <summary>Gets a narration ready, in English if everything is. Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if it is not usable.</summary>
    /// <param name="narration">Its file.</param>
    /// <param name="folder">Where the extractor left the map of the continent.</param>
    public static NarrationScreen Open(string narration, string folder)
    {
        var (data, letters) = (WorldMapData.Load(folder), NarrationLetterData.Load(folder));
        return data.EnglishMap is { } map && letters.English is { } english
            ? new NarrationScreen(new NarrationTimeline(NarrationData.Load(narration), data, isEnglish: true), data, map, english)
            : new NarrationScreen(new NarrationTimeline(NarrationData.Load(narration), data, isEnglish: false), data, data.Map, letters.Japanese);
    }

    public override void Load(string folder)
    {
        var letters = new NarrationLetters(_letters, LoadPictureAt(WorldMapData.PictureFile(folder, _letters.Picture)), _data.Box.Text);
        if (letters.MissingIn(string.Concat(_timeline.Cues.OfType<DialogueText>().Select(text => text.Text))) is { } missing)
        {
            throw new InvalidDataException($"{folder} does not have the letter '{missing}' of the narration. Run the extractor again, as the README says.");
        }

        _painter = new NarrationPainter(_data, new NarrationPictures(
            LoadPictureAt(WorldMapData.PictureFile(folder, _map), new Vector2I(NarrationData.MapPixels, NarrationData.MapPixels)),
            _data.Pictures.Where(name => name != _data.Map && name != _data.EnglishMap)
                .ToDictionary(name => name, name => LoadPictureAt(WorldMapData.PictureFile(folder, name))),
            _timeline.Cues.OfType<LoadMapPortrait>().Select(cue => cue.Id).Distinct()
                .ToDictionary(id => id, id => LoadPictureAt(Path.Combine(folder, "portraits", $"{id}.png"), PortraitSize)),
            letters));
    }

    public override void Accept() => _timeline.Accept();

    /// <summary>As in the original, the song goes on until the next one.</summary>
    public override void Skip() => _timeline.Skip();

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black);
        var grid = Grid();
        // Enough at each side even if the window ends in the middle of a pixel, and the original's screen starts in a whole one.
        var side = Mathf.CeilToInt((grid.Size.X - ScreenData.Width) / 2) + 1;
        var size = new Vector2I(ScreenData.Width + 2 * side, ScreenData.Height);
        var place = ((grid.Size - new Vector2(ScreenData.Width, ScreenData.Height)) / 2).Floor() - new Vector2(side, 0);
        DrawPainted(grid, size, place, pixels => _painter.Paint(pixels, size.X, _timeline));
    }

    /// <summary>With the pixels of the rest of the interface, or smaller ones if the original's screen would not fit.</summary>
    internal PixelGrid Grid()
    {
        var place = new Rect2(Vector2.Zero, Size);
        var usual = PixelGrid.Of(this, place);
        var fits = (int)Math.Min(usual.Scale * usual.Size.X / ScreenData.Width, usual.Scale * usual.Size.Y / ScreenData.Height);
        return fits >= usual.Scale ? usual : PixelGrid.Of(this, place, Math.Max(1, fits));
    }

    protected override void Tick()
    {
        _timeline.Tick();
        if (_timeline.IsLetterHeard)
        {
            this.Audio()?.NarrationLetter();
        }

        if (_timeline.HasFadedMusic)
        {
            this.Audio()?.Fade(isSlow: true);
        }
    }
}
