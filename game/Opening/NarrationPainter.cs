using Fe4.Core.Data;

namespace Fe4.Game.Opening;

/// <summary>What <see cref="NarrationPainter"/> paints with.</summary>
/// <param name="Others">Those of <see cref="WorldMapData.Pictures"/>, by their names.</param>
/// <param name="Portraits">By their numbers.</param>
public sealed record NarrationPictures(
    ConsolePicture Map, IReadOnlyDictionary<string, ConsolePicture> Others, IReadOnlyDictionary<int, ConsolePicture> Portraits, NarrationLetters Letters);

/// <summary>
/// Paints a narration as the console does: what lights up is taken from the colors of the map, and so are the lines of the paper, which go
/// over it. Unlike there, the map goes on at both sides of the original's screen.
/// </summary>
public sealed class NarrationPainter(WorldMapData data, NarrationPictures pictures)
{
    // The rest of the picture of a portrait is its mouth.
    private const int FaceWidth = 48;
    private const int Colors = 3;

    // The map with its lines, which always go together, and where what lights up is seen: where there is no line.
    private readonly byte[] _paper = PaperOf(pictures.Map, pictures.Others[data.Lines]);
    private readonly byte[] _beyond = PaperOf(PlainOf(pictures.Map, pictures.Others[data.Lines].Width), pictures.Others[data.Lines]);
    private readonly bool[] _canLight = LightOf(pictures.Map, pictures.Others[data.Lines]);
    private readonly ConsolePicture _box = pictures.Others[data.Box.Picture];
    private readonly byte[] _line = new byte[NarrationLetters.LineWidth * LetterSheet.Size];

    // What each pixel has before the light of the screen, and where the original's screen starts in it.
    private byte[] _colors = [];
    private int _width;
    private int _margin;

    private int End => data.View.Top + data.View.Height;

    /// <param name="screen">Where to paint all the lines of the original's screen.</param>
    /// <param name="width">How wide it is. The original's screen goes in the middle.</param>
    public void Paint(Span<byte> screen, int width, NarrationTimeline narration)
    {
        (_width, _margin) = (width, (width - ScreenData.Width) / 2);
        if (_colors.Length != width * ScreenData.Height * Colors)
        {
            _colors = new byte[width * ScreenData.Height * Colors];
        }

        Array.Clear(_colors);
        PaintMap(narration.Map);
        foreach (var marker in narration.Map.Markers)
        {
            PaintMarker(marker, narration.Map.MarkerColor);
        }

        foreach (var portrait in narration.Map.Portraits)
        {
            PaintSprite(pictures.Portraits[portrait.Id], 0, FaceWidth, portrait.X, portrait.Y, isFlipped: false, portrait.Floor);
        }

        PaintBox();
        if (narration.Text is { } text)
        {
            PaintText(text);
        }

        if (narration.IsWaiting)
        {
            var next = data.Box.Next;
            PaintOver(pictures.Others[narration.IsArrowDark ? next.Dark : next.Bright], next.X, next.Y);
        }

        for (var y = 0; y < ScreenData.Height; y++)
        {
            Light(screen, y, Math.Min(narration.Brightness, EdgeOf(y)));
        }
    }

    /// <summary>The plain paper around the map, which its corner has. Throws an <see cref="InvalidDataException"/> if it has nothing.</summary>
    private static ConsolePicture PlainOf(ConsolePicture map, int width)
    {
        var corner = map.At(0, 0);
        if (corner.IsEmpty)
        {
            throw new InvalidDataException("The map of the continent has no paper in its corner. Run the extractor again, as the README says.");
        }

        byte[] color = [(byte)(corner[0] << 3), (byte)(corner[1] << 3), (byte)(corner[2] << 3), byte.MaxValue];
        return new ConsolePicture(width, [.. Enumerable.Repeat(color, width * map.Height).SelectMany(channels => channels)]);
    }

    private static byte[] PaperOf(ConsolePicture map, ConsolePicture lines)
    {
        var paper = new byte[map.Width * map.Height * Colors];
        for (var y = 0; y < map.Height; y++)
        {
            var from = map.Line(y);
            var less = lines.LineAround(y);
            for (var x = 0; x < map.Width; x++)
            {
                var (at, line) = (x * ConsolePicture.Channels, x % lines.Width * ConsolePicture.Channels);
                for (var channel = 0; channel < Colors && from[at + Colors] != 0; channel++)
                {
                    paper[(y * map.Width + x) * Colors + channel] = (byte)Math.Max(0, from[at + channel] - (less[line + Colors] == 0 ? 0 : less[line + channel]));
                }
            }
        }

        return paper;
    }

    private static bool[] LightOf(ConsolePicture map, ConsolePicture lines)
    {
        var light = new bool[map.Width * map.Height];
        for (var i = 0; i < light.Length; i++)
        {
            light[i] = map.At(i % map.Width, i / map.Width).IsEmpty || lines.Around(i % map.Width, i / map.Width).IsEmpty;
        }

        return light;
    }

    private void PaintMap(WorldMapStage stage)
    {
        var (width, height) = (pictures.Map.Width, pictures.Map.Height);
        var (left, plain) = (stage.Camera.X - _margin, pictures.Others[data.Lines].Width);
        var (before, after) = (Math.Clamp(-left, 0, _width), Math.Clamp(left + _width - width, 0, _width));
        for (var y = data.View.Top; y < End; y++)
        {
            var line = Around(stage.Camera.Y + y, height);
            var paper = _paper.AsSpan(line * width * Colors, width * Colors);
            var beyond = _beyond.AsSpan(line * plain * Colors, plain * Colors);
            var row = _colors.AsSpan(y * _width * Colors, _width * Colors);
            paper.Slice((left + before) * Colors, (_width - before - after) * Colors).CopyTo(row[(before * Colors)..]);
            for (var x = 0; x < before; x++)
            {
                beyond.Slice(Around(left + x, plain) * Colors, Colors).CopyTo(row[(x * Colors)..]);
            }

            for (var x = _width - after; x < _width; x++)
            {
                beyond.Slice(Around(left + x, plain) * Colors, Colors).CopyTo(row[(x * Colors)..]);
            }
        }

        if (stage.Region is { } lit)
        {
            var region = pictures.Others[data.Regions.First(region => region.Region == lit).Picture];
            Take(region, 0, 0, stage, _ => stage.RegionLevel, channels: 1);
        }
        else if (stage.Shadow is { } shadow)
        {
            Take(pictures.Others[shadow.Picture], shadow.X, shadow.Y, stage, level => stage.ShadowLevels[level], Colors);
        }

        static int Around(int value, int size) => (value % size + size) % size;
    }

    /// <summary>Takes from the map what a picture has.</summary>
    /// <param name="levelOf">What it takes now, for what it takes when it is fully lit.</param>
    /// <param name="channels">How many of them lose something, from the first one.</param>
    private void Take(ConsolePicture picture, int left, int top, WorldMapStage stage, Func<int, int> levelOf, int channels)
    {
        for (var y = Math.Max(data.View.Top, top); y < Math.Min(End, top + picture.Height); y++)
        {
            var mapY = stage.Camera.Y + y;
            for (var x = Math.Max(-_margin, left); x < Math.Min(_width - _margin, left + picture.Width); x++)
            {
                var mapX = stage.Camera.X + x;
                var taken = picture.At(x - left, y - top);
                var place = mapY * pictures.Map.Width + mapX;
                if (taken.IsEmpty || mapX < 0 || mapX >= pictures.Map.Width || mapY >= pictures.Map.Height || !_canLight[place])
                {
                    continue;
                }

                // Where the map is empty, what lights up is seen as it is.
                var isEmpty = pictures.Map.At(mapX, mapY).IsEmpty;
                var at = (y * _width + _margin + x) * Colors;
                for (var channel = 0; channel < channels; channel++)
                {
                    var level = levelOf(taken[channel]);
                    _colors[at + channel] = (byte)(isEmpty ? level : Math.Max(0, _colors[at + channel] - level));
                }
            }
        }
    }

    private void PaintMarker(StageMarker marker, int color)
    {
        // The first ones go in front of the others.
        for (var i = marker.Seen - 1; i >= 0; i--)
        {
            var piece = marker.Marker.Pieces[i];
            var picture = pictures.Others[piece.Picture];
            var size = picture.Height;
            PaintSprite(picture, picture.Width > size ? color * size : 0, size, marker.X + piece.X, marker.Y + piece.Y, piece.Flipped, floor: 0);
        }
    }

    /// <param name="left">Where the part of the picture that is painted starts.</param>
    /// <param name="width">Of that part.</param>
    /// <param name="floor">The least that each channel has.</param>
    private void PaintSprite(ConsolePicture picture, int left, int width, int x, int y, bool isFlipped, int floor)
    {
        for (var row = 0; row < picture.Height; row++)
        {
            for (var column = 0; column < width; column++)
            {
                var pixel = isFlipped ? picture.At(left + width - 1 - column, picture.Height - 1 - row) : picture.At(left + column, row);
                if (!pixel.IsEmpty && y + row >= data.View.Top && y + row < End)
                {
                    Put(x + column, y + row, [Math.Max(pixel[0], (byte)floor), Math.Max(pixel[1], (byte)floor), Math.Max(pixel[2], (byte)floor)]);
                }
            }
        }
    }

    private void PaintBox()
    {
        var box = data.Box;
        PaintOver(_box, box.X, box.Y);
        for (var i = 0; i < box.HiddenRows * _box.Width; i++)
        {
            Put(box.X + i % _box.Width, box.Y + i / _box.Width, [0, 0, 0]);
        }
    }

    private void PaintText(NarrationText text)
    {
        var box = data.Box;
        for (var i = 0; i < NarrationText.LineCount; i++)
        {
            pictures.Letters.Draw(text.Lines[i], _line);
            var top = box.TextY + i * box.LineHeight - text.Scrolled;
            for (var at = 0; at < _line.Length; at++)
            {
                var y = top + at / NarrationLetters.LineWidth;
                // What goes up does it behind the edge of the text.
                if (_line[at] != 0 && y >= box.TextY)
                {
                    Put(box.TextX + at % NarrationLetters.LineWidth, y, pictures.Letters.ColorOf(_line[at]));
                }
            }
        }
    }

    private void PaintOver(ConsolePicture picture, int x, int y)
    {
        for (var i = 0; i < picture.Width * picture.Height; i++)
        {
            Put(x + i % picture.Width, y + i / picture.Width, picture.At(i % picture.Width, i / picture.Width));
        }
    }

    /// <param name="x">In the original's screen, like <paramref name="y"/>. It can be outside of it.</param>
    private void Put(int x, int y, ReadOnlySpan<byte> color)
    {
        if (!color.IsEmpty && x + _margin >= 0 && x + _margin < _width && y >= 0 && y < ScreenData.Height)
        {
            color.CopyTo(_colors.AsSpan((y * _width + _margin + x) * Colors, Colors));
        }
    }

    /// <summary>The most light that a line has. The map gets dark at its top and at its bottom.</summary>
    private int EdgeOf(int y)
    {
        var (fromTop, fromBottom) = (y - data.View.Top, End - 1 - y);
        return fromTop >= 0 && fromTop < data.View.TopEdge.Length ? data.View.TopEdge[fromTop]
            : fromBottom >= 0 && fromBottom < data.View.BottomEdge.Length ? data.View.BottomEdge[^(fromBottom + 1)]
            : ConsolePicture.Brightest;
    }

    private void Light(Span<byte> screen, int y, int brightness)
    {
        Span<byte> lit = stackalloc byte[ConsolePicture.Most + 1];
        for (var value = 0; value < lit.Length; value++)
        {
            lit[value] = ConsolePicture.Lit(value, brightness);
        }

        var to = y * _width * ConsolePicture.Channels;
        for (var from = y * _width * Colors; from < (y + 1) * _width * Colors; from += Colors)
        {
            screen[to++] = lit[_colors[from]];
            screen[to++] = lit[_colors[from + 1]];
            screen[to++] = lit[_colors[from + 2]];
            screen[to++] = byte.MaxValue;
        }
    }
}
