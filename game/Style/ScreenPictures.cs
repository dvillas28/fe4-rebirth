using Fe4.Core.Data;
using Fe4.Game.Map;
using Godot;

namespace Fe4.Game.Style;

/// <summary>A line or a column of the original's screen that has to be somewhere else, so that what it divides has another size.</summary>
/// <param name="From">In the original's screen, of <see cref="ScreenData.Width"/> x <see cref="ScreenData.Height"/>.</param>
/// <param name="To">In the one that is drawn, in the same pixels.</param>
/// <param name="Picture">The only one that it moves, or null for all of them and the shade. In the others it could leave a seam.</param>
public readonly record struct ScreenPin(int From, int To, string? Picture = null);

/// <summary>
/// How to fill a place with a screen of the original. Between two pins, or a pin and an edge, a picture grows or shrinks only through
/// the part of it that repeats, so nothing is deformed. A picture that has none there, or that does not go from one to the other,
/// keeps its size and stays next to the end that it touches, or in the middle.
/// </summary>
/// <param name="Columns">From left to right. The edges are not here.</param>
/// <param name="Lines">From top to bottom. The shade follows them.</param>
/// <param name="Shade">How much of the original's shade to take, from 0 to 1.</param>
public sealed record ScreenLayout(IReadOnlyList<ScreenPin> Columns, IReadOnlyList<ScreenPin> Lines, float Shade = 1)
{
    /// <summary>For the screens with only one frame, or with none.</summary>
    public static ScreenLayout Whole { get; } = new([], []);

    /// <summary>For those that are drawings, as the castle and the town: at its size, in the middle, with black around.</summary>
    public static ScreenLayout Drawing { get; } = new([], []) { IsDrawing = true };

    public bool IsDrawing { get; private init; }

    public bool IsSameAs(ScreenLayout? other) => other is not null
        && Shade == other.Shade && IsDrawing == other.IsDrawing && Columns.SequenceEqual(other.Columns) && Lines.SequenceEqual(other.Lines);
}

/// <summary>
/// The full screens of the original. This is the only place that opens them, darkens them and changes their size.
/// <see cref="ScreenBackdrop"/> puts one on the screen.
/// </summary>
public sealed class ScreenPictures
{
    private const int Channels = 4;

    // Of the pictures, so that one of another size is known before playing too.
    private static readonly Dictionary<Vector2I, string[]> Sizes = new()
    {
        [new(256, 224)] =
        [
            "units", "menu-paper", "items", "skills", "armies", "courtyard", "town", "secondhand-back", "secondhand-front", "repair-back",
            "repair-front", "depot-back", "depot-front", "augury-back", "augury-front", "class-change-back", "class-change-front", "save",
            "game-over-letters", "game-over-shadow",
        ],
        [new(256, 88)] = ["sheet-header", "items-order"],
        [new(256, 280)] = ["sheet-body"],
        [new(256, 136)] = ["blood-frame", "blood-wheel"],
        [new(256, 152)] = ["army"],
        [new(256, 64)] = ["courtyard-commands", "courtyard-commands-off"],
        [new(128, 256)] = ["items-in-sheet"],
        [new(224, 16)] = ["banners"],
        [new(192, 16)] = ["blood-crests"],
        [new(32, 8)] = ["blood-glint", "blood-glint-loptous"],
        [new(64, 16)] = ["blood-glint-major"],
        [new(112, 32)] = ["save-title"],
        [new(208, 32)] = ["save-row", "save-row-auto"],
        [new(48, 48)] = ["save-confirm"],
        [new(128, 16)] = ["save-sword"],
        [new(8, 16)] = ["mark-order"],
        [new(32, 16)] = ["mark-next-shop"],
        [new(16, 16)] =
        [
            "mark-advantage", "mark-more-left", "mark-more-down", "mark-star", "mark-drop", "mark-hand", "mark-hand-shop", "mark-target",
        ],
    };

    private readonly string _folder;
    private readonly ScreenData _data;
    private readonly Dictionary<string, Picture> _pictures;

    /// <summary>Throws an <see cref="IOException"/> or <see cref="InvalidDataException"/> if the files are not usable.</summary>
    /// <param name="folder">Where the extractor left the screens.</param>
    public ScreenPictures(string folder)
    {
        _folder = folder;
        _data = ScreenData.Load(folder);
        // All of them now, so that a damaged file is known before playing.
        _pictures = _data.Pictures.ToDictionary(picture => picture.Name, Load);
        foreach (var (size, names) in Sizes)
        {
            foreach (var name in names)
            {
                if (Find(name) is var picture && size != new Vector2I(picture.Width, picture.Height))
                {
                    throw Missing($"a picture {name} of {size}");
                }
            }
        }

        // The rest of what whoever plays would only find later.
        foreach (var picture in new[] { "sheet-header", "sheet-body" })
        {
            if (this["sheet"].Layers.Count(layer => layer.Picture == picture) != 1)
            {
                throw Missing($"the screen sheet with one {picture}");
            }
        }

        _ = this["save"];
        UnitList = CutUnitList();
        var icons = Path.Combine(folder, "..", "icons");
        Icons = IconData.Load(icons);
        foreach (var (name, height) in new[] { ("skills", 48), ("weapon-types", 32) })
        {
            using var image = PictureFile.LoadImage(IconData.PictureFile(icons, name));
            if (image.GetSize() != new Vector2I(IconData.Columns * IconData.Size, height))
            {
                throw Missing($"the icons of {name} with their original size");
            }

            image.Convert(Image.Format.Rgba8);
            _pictures.Add($"icons-{name}", new Picture(image.GetWidth(), height, image.GetData(), [], []));
        }

        if (_data.Screens.SelectMany(screen => screen.Layers).FirstOrDefault(layer => layer.Lines > Find(layer.Picture).Height) is { } layer)
        {
            throw Missing($"a picture {layer.Picture} with {layer.Lines} lines");
        }

        if (Enum.GetValues<HolyBloodline>().Except(_data.Bloodlines.Select(mark => mark.Bloodline)).ToArray() is [var bloodline, ..])
        {
            throw Missing($"the marks of {bloodline}");
        }
    }

    /// <summary>Where the marks of the page of holy blood go.</summary>
    public IReadOnlyList<BloodMark> Bloodlines => _data.Bloodlines;

    /// <summary>How long each picture of the sword of the saved games lasts, in frames of the original.</summary>
    public IReadOnlyList<int> SwordTicks => _data.SwordTicks;

    /// <summary>Where the shadow of the end of the game is in each frame, since it starts to move.</summary>
    public IReadOnlyList<ScreenPoint> GameOverShadow => _data.GameOverShadow;

    /// <summary>
    /// The list of units in two layers: <see cref="UnitListTop"/>, with the lines between its three boxes, and the rest, without them. So
    /// it can be wider without repeating those lines.
    /// </summary>
    public Screen UnitList { get; }

    public IconData Icons { get; }

    public const string UnitListTop = "units-top";
    private const string UnitListRest = "units-rest";

    // In the picture: how many lines the boxes take, with the ornaments below them, and where what repeats in each part starts.
    private const int UnitListCut = 34;
    private static readonly RepeatedPart UnitListTopPart = new(80, 80, 56);
    private static readonly RepeatedPart UnitListRestPart = new(64, 64, 112);

    private Screen CutUnitList()
    {
        var screen = this["units"];
        if (screen.Layers is not [{ Picture: "units", X: 0, Y: 0 } layer])
        {
            throw Missing("the screen units with only its picture");
        }

        var whole = Find("units");
        Cut(UnitListTop, 0, UnitListCut, UnitListTopPart, []);
        Cut(UnitListRest, UnitListCut, whole.Height, UnitListRestPart, whole.Rows);
        return screen with
        {
            Layers = [layer with { Picture = UnitListRest, Y = UnitListCut }, layer with { Picture = UnitListTop }],
        };

        void Cut(string name, int top, int bottom, RepeatedPart columns, Repeat[] rows)
        {
            var pixels = whole.Pixels[(top * whole.Width * Channels)..(bottom * whole.Width * Channels)];
            _pictures.Add(name, new Picture(
                whole.Width,
                bottom - top,
                pixels,
                PartsOf(name, [columns], whole.Width, IsSameColumn),
                [.. rows.Where(row => row.First >= top && row.End <= bottom).Select(row => row with { First = row.First - top, End = row.End - top })]));

            bool IsSameColumn(int one, int other) => Enumerable.Range(0, bottom - top).All(y =>
                pixels.AsSpan((y * whole.Width + one) * Channels, Channels).SequenceEqual(pixels.AsSpan((y * whole.Width + other) * Channels, Channels)));
        }
    }

    public Screen this[string name] => _data.Screens.FirstOrDefault(screen => screen.Name == name) ?? throw Missing($"the screen {name}");

    /// <summary>One of the pictures as it is, or a part of it. Whoever asks for it has to dispose of it.</summary>
    public ImageTexture TextureOf(string name, Rect2I? region = null)
    {
        using var image = ImageOf(name, region);
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>The same, to change it before showing it.</summary>
    public Image ImageOf(string name, Rect2I? region = null)
    {
        var picture = Find(name);
        var image = Image.CreateFromData(picture.Width, picture.Height, false, Image.Format.Rgba8, picture.Pixels);
        if (region is not { } part)
        {
            return image;
        }

        using (image)
        {
            return new Rect2I(Vector2I.Zero, image.GetSize()).Encloses(part)
                ? image.GetRegion(part)
                : throw Missing($"a picture {name} with {part}");
        }
    }

    /// <summary>Draws a whole screen, of any size.</summary>
    /// <param name="size">In pixels of the original.</param>
    public Image Compose(Screen screen, Vector2I size, ScreenLayout layout)
    {
        var pixels = new byte[size.X * size.Y * Channels];
        for (var i = Channels - 1; i < pixels.Length; i += Channels)
        {
            pixels[i] = byte.MaxValue;
        }

        var shade = ShadeOf(screen, size.Y, layout);
        foreach (var layer in screen.Layers)
        {
            var picture = Find(layer.Picture);
            var columns = Map(layer.X, picture.Width, ScreenData.Width, size.X, layout.IsDrawing ? null : PinsOf(layout.Columns, layer.Picture), picture.Columns);
            var lines = Map(layer.Y, layer.Lines ?? picture.Height, ScreenData.Height, size.Y, layout.IsDrawing ? null : PinsOf(layout.Lines, layer.Picture), picture.Rows);
            for (var y = 0; y < size.Y; y++)
            {
                if (lines[y] < 0)
                {
                    continue;
                }

                for (var x = 0; x < size.X; x++)
                {
                    var from = (lines[y] * picture.Width + columns[x]) * Channels;
                    if (columns[x] < 0 || picture.Pixels[from + Channels - 1] == 0)
                    {
                        continue;
                    }

                    var to = (y * size.X + x) * Channels;
                    for (var channel = 0; channel < Channels - 1; channel++)
                    {
                        var less = layer.IsShaded ? shade[y][channel] : 0;
                        pixels[to + channel] = (byte)Math.Max(0, picture.Pixels[from + channel] - less);
                    }
                }
            }
        }

        return Image.CreateFromData(size.X, size.Y, false, Image.Format.Rgba8, pixels);
    }

    /// <summary>Which line or column of a picture goes in each one of the place, or -1.</summary>
    /// <param name="start">Of the picture, in the original's screen.</param>
    /// <param name="screen">How much the original's screen has.</param>
    /// <param name="place">How much the place has.</param>
    /// <param name="pins">Null for a drawing.</param>
    private static int[] Map(int start, int length, int screen, int place, ScreenPin[]? pins, Repeat[] parts)
    {
        if (pins is null)
        {
            // What a picture has outside of the original's screen is not seen here either.
            var margin = (place - screen) / 2;
            return [.. Enumerable.Range(0, place).Select(i => i - margin)
                .Select(i => i >= 0 && i < screen && i >= start && i < start + length ? i - start : -1)];
        }

        var map = new int[place];
        Array.Fill(map, -1);
        foreach (var (from, to) in Sections(screen, place, pins))
        {
            // What the picture has in this section of the screen, counted from its own start.
            var (first, last) = (Math.Max(from.Start, start) - start, Math.Min(from.End, start + length) - start);
            if (last <= first)
            {
                continue;
            }

            var room = to.End - to.Start;
            var (isAtStart, isAtEnd) = (first + start == from.Start, last + start == from.End);
            // Only what is in this section of the part that repeats.
            var part = isAtStart && isAtEnd
                ? parts.Select(part => part with { First = Math.Max(part.First, first), End = Math.Min(part.End, last) })
                    .Where(part => part.End - part.First >= part.Size && room >= part.First - first + last - part.End)
                    .MaxBy(part => part.End - part.First)
                : null;
            var margin = isAtStart && isAtEnd ? (room - (last - first)) / 2 : isAtEnd ? room - (last - first) : first + start - from.Start;
            for (var i = 0; i < room; i++)
            {
                // With a part that repeats, the end goes right after the last time, even if that one is not whole.
                var at = part is null ? first + i - margin
                    : i < part.First - first ? first + i
                    : room - i <= last - part.End ? last - (room - i)
                    : part.First + (i - (part.First - first)) % part.Size;
                if (at >= first && at < last)
                {
                    map[to.Start + i] = at;
                }
            }
        }

        return map;
    }

    private static ScreenPin[] PinsOf(IReadOnlyList<ScreenPin> pins, string? picture) =>
        [.. pins.Where(pin => pin.Picture is null || pin.Picture == picture)];

    private static IEnumerable<((int Start, int End) From, (int Start, int End) To)> Sections(int screen, int place, ScreenPin[] pins)
    {
        var last = new ScreenPin(0, 0);
        foreach (var pin in pins.Append(new ScreenPin(screen, place)))
        {
            if (pin.From <= last.From || pin.To < last.To)
            {
                throw new ArgumentException($"{pin} is not after {last}.", nameof(pins));
            }

            yield return ((last.From, pin.From), (last.To, pin.To));
            last = pin;
        }
    }

    /// <summary>What each line of the place loses of each channel, out of 255.</summary>
    /// <remarks>The bands grow in proportion, except for those of only one line, which are the shadow of an edge.</remarks>
    private static int[][] ShadeOf(Screen screen, int height, ScreenLayout layout)
    {
        var shade = Enumerable.Repeat(new int[Channels - 1], height).ToArray();
        var bands = screen.Shade.SelectMany(band => Enumerable.Repeat((Band: band, IsEdge: band.Lines == 1), band.Lines)).ToArray();
        if (bands.Length == 0)
        {
            return shade;
        }

        if (layout.IsDrawing)
        {
            var before = (height - bands.Length) / 2;
            for (var i = 0; i < height; i++)
            {
                shade[i] = LevelsOf(bands[Math.Clamp(i - before, 0, bands.Length - 1)].Band);
            }

            return shade;
        }

        foreach (var (from, to) in Sections(bands.Length, height, PinsOf(layout.Lines, null)))
        {
            var lines = bands[from.Start..from.End];
            var edges = lines.Count(line => line.IsEdge);
            var growth = Math.Max(0, (float)(to.End - to.Start - edges) / Math.Max(1, lines.Length - edges));
            var end = (float)to.Start;
            var next = to.Start;
            foreach (var (band, isEdge) in lines)
            {
                end += isEdge ? 1 : growth;
                for (; next < Math.Min(Mathf.RoundToInt(end), to.End); next++)
                {
                    shade[next] = LevelsOf(band);
                }
            }
        }

        return shade;

        int[] LevelsOf(ShadeBand band) =>
            [.. new[] { band.Red, band.Green, band.Blue }.Select(level => Mathf.RoundToInt(layout.Shade * level * byte.MaxValue / WindowShade.Darkest))];
    }

    private Picture Find(string name) => _pictures.GetValueOrDefault(name) ?? throw Missing($"the picture {name}");

    private Picture Load(ScreenPicture picture)
    {
        using var image = PictureFile.LoadImage(ScreenData.PictureFile(_folder, picture.Name));
        image.Convert(Image.Format.Rgba8);
        var (width, height) = (image.GetWidth(), image.GetHeight());
        var pixels = image.GetData();
        return new(width, height, pixels, PartsOf(picture.Name, picture.Columns, width, IsSameColumn), PartsOf(picture.Name, picture.Rows, height, IsSameLine));

        bool IsSameColumn(int one, int other) => Enumerable.Range(0, height).All(y => IsSame(y * width + one, y * width + other, 1));

        bool IsSameLine(int one, int other) => IsSame(one * width, other * width, width);

        bool IsSame(int one, int other, int count) =>
            pixels.AsSpan(one * Channels, count * Channels).SequenceEqual(pixels.AsSpan(other * Channels, count * Channels));
    }

    private Repeat[] PartsOf(string name, RepeatedPart[] parts, int length, Func<int, int, bool> isSame) =>
    [
        .. parts.Select(part =>
        {
            // The last one can go on for less than a tile. With all of it, the picture can be cut right before its edge.
            var end = part.Last + part.Size;
            if (end > length)
            {
                throw Missing($"a picture {name} that repeats until {end}");
            }

            while (end < length && isSame(end, end - part.Size))
            {
                end++;
            }

            return new Repeat(part.First, part.Size, end);
        }),
    ];

    private InvalidDataException Missing(string what) => new($"{_folder} does not have {what}. Run the extractor again, as the README says.");

    /// <param name="Pixels">Four bytes for each one, by lines.</param>
    private sealed record Picture(int Width, int Height, byte[] Pixels, Repeat[] Columns, Repeat[] Rows);

    /// <summary>From <paramref name="First"/> to <paramref name="End"/> it is the same again after each <paramref name="Size"/>.</summary>
    private sealed record Repeat(int First, int Size, int End);
}
