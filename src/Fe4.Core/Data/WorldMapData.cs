using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fe4.Core.Data;

/// <summary>
/// What the original draws under the narration of <see cref="NarrationData"/>: the map of the continent, what lights up on it, the markers and
/// the box of the text. It is drawn in a screen of <see cref="ScreenData.Width"/> by <see cref="ScreenData.Height"/> pixels, and the times are
/// in its frames.
/// </summary>
/// <remarks>
/// The colors of <see cref="Lines"/>, of the regions and of the shadows are not drawn: they are what each one takes from each channel of the map
/// behind it. Where the lines have something, only they count: a region or a shadow is behind them.
/// </remarks>
/// <param name="Pictures">See <see cref="PictureFile"/>.</param>
/// <param name="Map">The whole continent, with the names that the Japanese ROM writes.</param>
/// <param name="EnglishMap">
/// The same with those of the English ROM, or null without it. It has a transparent pixel, where the color of the region or of the shadow is seen
/// as it is, and black without them.
/// </param>
/// <param name="Lines">The folds of the paper. They repeat over the whole map from its corner, and move with it.</param>
/// <param name="Regions">Those that the narration lights up.</param>
/// <param name="Markers">Those that the narration shows.</param>
public sealed record WorldMapData(
    string[] Pictures,
    string Map,
    string? EnglishMap,
    string Lines,
    WorldMapView View,
    WorldMapRegion[] Regions,
    WorldMapLight Light,
    WorldMapMarker[] Markers,
    WorldMapMarkerTimes MarkerTimes,
    WorldMapPortraitFade PortraitFade,
    WorldMapBox Box)
{
    public const int Brightest = 15;
    public const int MostOfChannel = 31;

    private const string FileName = "world-map.json";

    public static string PictureFile(string folder, string name) => Path.Combine(folder, $"{name}.png");

    public void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, FileName));
        JsonSerializer.Serialize(stream, this, JsonFormat.Options);
    }

    public static WorldMapData Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<WorldMapData>(stream, JsonFormat.ExtractedData)
                ?? throw new InvalidDataException("It is empty.");
            data.Validate();
            return data;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"{path} does not describe the map of the continent. {error.Message} Run the extractor again, as the README says.", error);
        }
    }

    private void Validate()
    {
        Require(Pictures is { Length: > 0 } && Pictures.All(name => name is { Length: > 0 }), "A picture has no name.");
        Require(IsPicture(Map) && (EnglishMap is null || IsPicture(EnglishMap)) && IsPicture(Lines), "The map or its lines have no picture.");
        Require(
            View is { Width: > 0, Height: > 0, FadeInTicks: > 0, FadeOutTicks: > 0, ScrollStep: > 0 } && IsFade(View.TopEdge) && IsFade(View.BottomEdge),
            "What is seen of the map lacks something.");
        Require(
            Regions is not null && Regions.All(region => region is not null && Enum.IsDefined(region.Region) && IsPicture(region.Picture))
            && Regions.DistinctBy(region => region.Region).Count() == Regions.Length,
            "A region has no picture, or is twice.");
        Require(Light is { Ticks: > 0 } && AreLevels(Light.Levels), "The light of the regions has no levels.");
        Require(
            Markers is not null && Markers.All(IsMarker) && Markers.DistinctBy(marker => marker.Marker).Count() == Markers.Length,
            "A marker lacks its pieces or a picture, or is twice.");
        Require(
            MarkerTimes is { PieceTicks: > 0, ColorTicks: > 0, Colors: > 0, ShadowSteps: > 0, ShadowInTicks: > 0, ShadowOutTicks: > 0 },
            "The markers have no times.");
        Require(PortraitFade is { InTicks: > 0, OutTicks: > 0 } && AreLevels(PortraitFade.Floors), "The portraits have no fade.");
        Require(
            Box is { HiddenRows: >= 0, LineHeight: > 0, LetterTicks: > 0, Text: not null, Next: not null } && IsPicture(Box.Picture)
            && IsPicture(Box.Next.Bright) && IsPicture(Box.Next.Dark) && Box.Next.DarkTicks > 0 && Box.Next.DarkTicks < Box.Next.Ticks,
            "The box of the text lacks something.");
        Require(Box.Text!.HasColors, "The letters of the box have an unknown color.");
    }

    private bool IsPicture(string? name) => name is not null && Pictures.Contains(name);

    private static bool IsFade(int[]? levels) => levels is { Length: > 0 } && levels.All(level => level is >= 0 and <= Brightest);

    private static bool AreLevels(int[]? levels) => levels is { Length: > 0 } && levels.All(level => level is >= 0 and <= MostOfChannel);

    private bool IsMarker(WorldMapMarker? marker) =>
        marker is { Marker: >= 0 and < NarrationData.Markers, Pieces.Length: > 0 }
        && marker.Pieces.All(piece => piece is not null && IsPicture(piece.Picture))
        && (marker.Shadow is null || IsPicture(marker.Shadow.Picture));

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException(problem);
        }
    }
}

/// <summary>
/// The part of the screen that shows the map. The rest is black, but for the box of the text. The place of <see cref="ScrollWorldMap"/> is that of
/// the corner of the screen, and not of this part.
/// </summary>
/// <param name="Left">In pixels of the screen, like the other sizes. Nothing shows to the left, not even the markers.</param>
/// <param name="TopEdge">The most brightness that each of the first lines has, out of <see cref="WorldMapData.Brightest"/>.</param>
/// <param name="BottomEdge">The same for each of the last lines.</param>
/// <param name="FadeInTicks">How long the screen takes to get one level brighter, from black.</param>
/// <param name="FadeOutTicks">How long it takes to get one level darker, at the end or when Start skips the narration.</param>
/// <param name="ScrollStep">How many pixels the map moves in each frame, down or up and to a side at once, until each one gets there.</param>
public sealed record WorldMapView(
    [property: JsonRequired] int Left,
    [property: JsonRequired] int Top,
    [property: JsonRequired] int Width,
    [property: JsonRequired] int Height,
    int[] TopEdge,
    int[] BottomEdge,
    [property: JsonRequired] int FadeInTicks,
    [property: JsonRequired] int FadeOutTicks,
    [property: JsonRequired] int ScrollStep);

/// <param name="Picture">Goes at the corner of the screen, and has what it takes from the map when it is fully lit.</param>
public sealed record WorldMapRegion([property: JsonRequired] MapRegion Region, string Picture);

/// <summary>How a region lights up. It goes back to normal through the same levels.</summary>
/// <param name="Levels">How much red it takes from the map in each step, out of <see cref="WorldMapData.MostOfChannel"/>.</param>
/// <param name="Ticks">How long each step takes.</param>
public sealed record WorldMapLight(int[] Levels, [property: JsonRequired] int Ticks);

/// <summary>What <see cref="ShowMarker"/> draws.</summary>
/// <param name="Marker">Its number there.</param>
/// <param name="Pieces">In the order in which they appear. The first ones go in front of the others.</param>
/// <param name="Shadow">Null if it has none.</param>
public sealed record WorldMapMarker([property: JsonRequired] int Marker, WorldMapPiece[] Pieces, WorldMapShadow? Shadow);

/// <param name="Picture">
/// If it is wider than high, it has a square for each color of <see cref="WorldMapMarkerTimes.Colors"/>.
/// </param>
/// <param name="X">From the place of the marker, like <paramref name="Y"/>.</param>
/// <param name="Flipped">Whether both its sides and its top and bottom change places.</param>
public sealed record WorldMapPiece(string Picture, [property: JsonRequired] int X, [property: JsonRequired] int Y, [property: JsonRequired] bool Flipped);

/// <summary>What lights up around a castle when all the pieces of its marker are there.</summary>
/// <param name="X">In pixels of the screen, like <paramref name="Y"/>, and not from the place of the marker.</param>
public sealed record WorldMapShadow(string Picture, [property: JsonRequired] int X, [property: JsonRequired] int Y);

/// <param name="PieceTicks">How long each piece takes to appear after the one before.</param>
/// <param name="Colors">How many colors the pieces that shine go through before starting again.</param>
/// <param name="ColorTicks">How long each one lasts.</param>
/// <param name="ShadowSteps">
/// In how many equal steps a shadow lights up, and then goes away. Each way also has a step without changes before them and two after them.
/// </param>
/// <param name="ShadowInTicks">How long each step takes while it lights up.</param>
/// <param name="ShadowOutTicks">The same, while it goes away.</param>
public sealed record WorldMapMarkerTimes(
    [property: JsonRequired] int PieceTicks,
    [property: JsonRequired] int Colors,
    [property: JsonRequired] int ColorTicks,
    [property: JsonRequired] int ShadowSteps,
    [property: JsonRequired] int ShadowInTicks,
    [property: JsonRequired] int ShadowOutTicks);

/// <summary>How a portrait appears and goes away over the map.</summary>
/// <param name="Floors">
/// The least that each channel has in each step as it appears, out of <see cref="WorldMapData.MostOfChannel"/>. As it goes away, they go the other
/// way, and after the last one it is gone.
/// </param>
public sealed record WorldMapPortraitFade(int[] Floors, [property: JsonRequired] int InTicks, [property: JsonRequired] int OutTicks);

/// <summary>The box of the text, which stays under the map even without a text.</summary>
/// <param name="HiddenRows">How many of its first rows the original leaves in black, because it is still changing from the map to the box.</param>
/// <param name="TextX">Where the first line starts, like <paramref name="TextY"/>.</param>
/// <param name="LineHeight">From one line to the next.</param>
/// <param name="LetterTicks">How long each letter takes, whatever the speed that the player chose.</param>
public sealed record WorldMapBox(
    string Picture,
    [property: JsonRequired] int X,
    [property: JsonRequired] int Y,
    [property: JsonRequired] int HiddenRows,
    [property: JsonRequired] int TextX,
    [property: JsonRequired] int TextY,
    [property: JsonRequired] int LineHeight,
    WindowText Text,
    [property: JsonRequired] int LetterTicks,
    WorldMapNext Next);

/// <summary>The arrow that asks for a button. It is dark for a while, and then bright.</summary>
/// <param name="Ticks">How long both last.</param>
/// <param name="DarkTicks">How long the dark one lasts.</param>
public sealed record WorldMapNext(
    string Bright,
    string Dark,
    [property: JsonRequired] int X,
    [property: JsonRequired] int Y,
    [property: JsonRequired] int Ticks,
    [property: JsonRequired] int DarkTicks);
