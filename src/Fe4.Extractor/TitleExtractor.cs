using System.Buffers.Binary;
using Fe4.Core.Data;

namespace Fe4.Extractor;

/// <param name="Pictures">By the name of their file, without the extension.</param>
public sealed record ExtractedTitle(TitleData Data, IReadOnlyDictionary<string, Image> Pictures)
{
    public void Save(string folder)
    {
        Data.Save(folder);
        foreach (var (name, image) in Pictures)
        {
            PngWriter.Write(image, TitleData.PictureFile(folder, name));
        }
    }
}

/// <summary>
/// Reads the title screen, how it is put together after the intro, and how it goes away. The English ROM only has other letters, with their
/// own shadow and light: everything else comes from the Japanese one. The scenes of the intro are not here.
/// </summary>
public sealed class TitleExtractor(Rom japanese, Rom? english = null)
{
    private const int Tile = TileGraphics.Size;
    private const int Columns = 32;
    private const int MapSize = 0x800;
    private const int BytesPerColor = 2;
    // The palettes of the title leave out the first color, which does not show.
    private const int ShownColors = TileGraphics.ColorsPerPalette - 1;

    // The background is that of the screen of saving, with the same colors.
    private const int BackgroundTiles = 0x9C8000;
    // Some that the title does not load follow these.
    private const int BackgroundTilesSize = 0x4000;
    private const int BackgroundTilesUnpacked = 0x4800;
    private const int BackgroundMap = 0x9CBBB7;
    private const int BackgroundColors = 0x9CBFA1;
    private const int BackgroundColorsSize = 0x200;
    private const int BackgroundTop = 4;
    private const int BackgroundPalettes = 8;

    private const int SpriteTiles = 0xF57E44;
    private const int SpriteTilesSize = 0x2C80;
    private const int SwordPalette = 2;
    private const int SwordColors = 0xE0271D;
    private const int EmblemPalette = 4;
    private const int EmblemColors = 0xE02769;
    private const int Sprites = 0x99FEAC;
    private const int BytesPerSprite = 13;
    private const int FlyingSword = 0x99FE92;
    private const int SwordTrail = 0x99FE9F;
    private const int SwordSteps = 0x99FF48;
    private const int SwordStepsEnd = 0x80;
    private const int MostSwordSteps = 64;

    // The instructions with the address of the letters, their map, and the graphics and maps of the light and the shadow.
    private const int LettersTiles = 0x95EE77;
    private const int LettersMap = 0x95EEAF;
    private const int EffectTiles = 0x95EF58;
    private const int LightMap = 0x95EF81;
    private const int ShadowMap = 0x95EFAA;
    private const int LettersTilesSize = 0x2200;
    private const int EffectTilesSize = 0xB00;
    private const int LightMapSize = 0x1000;
    private const int FirstEffectTile = 0x20;
    // The ones before are of the intro, and nothing of the title uses them.
    private const int NamePalette = 3;
    private const int SubtitlePalette = 2;
    private const int CopyrightPalette = 4;
    private const int NameColors = 0xE026C3;
    private const int SubtitleColors = 0xE026FF;
    private const int CopyrightColors = 0xE02759;
    private const int CopyrightColorCount = 9;
    private const int LightColors = 0xE0273B;
    private const int LightColorCount = 12;
    private const int ShadowColors = 0xE02753;
    private const int ShadowColorCount = 3;
    private const int ColorsPerSmallPalette = 4;
    private const int ShadowPalette = 3;

    // The original loads the letters in parts: the name first, and then these three.
    private const int LettersParts = 0x97F442;
    private const int LettersInMemory = 0x7F6000;

    private const int IntroCues = 0x97EC63;
    private const int TitleCues = 0x97F12D;
    private const int ExitCues = 0x97F15D;
    private const int FadeIn = 0x97F57D;
    private const int FadeOut = 0x97F5C7;
    private const int EndOfFade = 0xFF;
    private const int MostFadeFrames = 256;
    private const int NoPicture = 0x80;

    private const int SetUpLastScene = 0x95EE00;
    private const int PlayLastSong = 0x9BFB9F;
    private const int Load = 0x95F248;

    // Those that go on in every frame, and the place that each one takes in the list of what goes on. Another one in the same place ends it, as
    // the shadow does with the light. The original calls the rest only once.
    private const int CalledOnce = 0x80;
    private static readonly Dictionary<int, int> Places = new()
    {
        [0x95FCCC] = 0,
        [0x95FCF4] = 0,
        [0x9BF77A] = 1,
        [DimColors] = 4,
        [0x9BF332] = 6,
        [0x9BFA11] = 7,
        [0x9BF65C] = 7,
        [0x9BF6D6] = 7,
    };

    private const int DimColors = 0x9BFAC6;

    // Halves the colors and darkens them, loads the screen of saving, and shows it.
    private static readonly int[] ExitRoutines =
        [DimColors, 0x95F440, Load, 0x9BFA58, Load, 0x9BFA6E, Load, Load, Load, 0x9BFA85, 0x9BFAA1, 0x9BFB68];

    // What each routine of the list of cues does. Null is for those that only prepare something.
    private static readonly Dictionary<int, TitleEvent?> Cues = new()
    {
        [SetUpLastScene] = TitleEvent.Letters,
        [0x95F3E7] = TitleEvent.Flash,
        [0x9BFA11] = TitleEvent.Fall,
        [0x9BF218] = TitleEvent.Subtitle,
        [0x9BF332] = TitleEvent.Sword,
        [0x9BF77A] = TitleEvent.Background,
        [0x9BF65C] = TitleEvent.Light,
        [0x9BFD71] = TitleEvent.Stroke,
        [0x9BFD8C] = TitleEvent.Stroke,
        [0x9BFD99] = TitleEvent.Stroke,
        [0x9BFDA6] = TitleEvent.Stroke,
        [0x9BFDB3] = TitleEvent.Stroke,
        [0x9BFDC0] = TitleEvent.Stroke,
        [0x9BFDD2] = TitleEvent.Stroke,
        [0x9BFDDF] = TitleEvent.Stroke,
        [0x9BFDEC] = TitleEvent.Stroke,
        [0x9BFDF9] = TitleEvent.Stroke,
        [0x9BFE06] = TitleEvent.Stroke,
        [0x9BFAB7] = TitleEvent.AcceptsStart,
        [0x9BF6D6] = TitleEvent.Shadow,
        [0x95FCCC] = TitleEvent.FadeIn,
        [0x95FCF4] = TitleEvent.FadeOut,
        [0x9BDF9F] = TitleEvent.End,
        [Load] = null,
        [0x96D659] = null, // Stops the changes of color.
        [0x95F3D3] = null, // The colors of the name, with Letters.
        [0x9BFBB8] = null, // The sound of the flash.
        [0x9BE791] = null, // Stops the waves of the intro.
        [0x9BFB73] = null, // The intro ends.
        [0x95F426] = null, // The colors of the shadow.
    };

    private const int StrokeCount = 11;

    // The instructions that move the parts, and the places of the numbers that they have.
    private const int FallHeight = 0x95EE14;
    private const int FallTicks = 0x9BFA4B;
    private const int LightStart = 0x9BF66B;
    private const int LightStep = 0x9BF6B4;
    private const int LightEnd = 0x9BF6BC;
    private const int ShadowFrames = 0x9BF6EC;
    private const int ShadowTicksDown = 0x9BF72B;
    private const int ShadowTicksRight = 0x9BF74A;
    private const int FirstShadowColor = 0x95F426;
    private const int TrailDelay = 0x9BF373;
    private const int TrailCount = 3;
    private const int KeptPlaces = 16;

    // Where the English ROM goes on with the light, and the place where it jumps.
    private const int EnglishLight = 0x422B80;

    // How the colors change: how, from which one, how many, how long each step takes, and towards which ones.
    private const int LettersFade = 0x99FDC5;
    private const int FlashFade = 0x99FDCD;
    private const int SubtitleFade = 0x99FDD5;
    private const int ShadowFade = 0x99FE18;
    private const int ExitLetters = 0x99FE20;
    private const int ExitSword = 0x99FE25;
    private const int ExitEmblem = 0x99FE2A;
    private const int ToBlack = 5;
    private const int ToColors = 7;
    private const int FirstSpriteColor = 128;
    // The subtitle starts with the first color of the sea of the intro, after it is left with half of each channel.
    private const int SeaColors = 0xE02667;

    private readonly Dictionary<string, Image> _images = [];

    public ExtractedTitle Extract()
    {
        _images.Clear();
        var background = ReadBackground();
        var sheet = new TileSheet().Add(0, Decompressor.Decompress(japanese, SpriteTiles, SpriteTilesSize))
            .Color(SwordPalette, 1, Colors(SwordColors, ShownColors)).Color(EmblemPalette, 1, Colors(EmblemColors, ShownColors));
        var sword = ReadSprite("sword", sheet, Sprites, SwordPalette);
        var strokes = Enumerable.Range(1, StrokeCount)
            .Select(i => ReadSprite($"emblem-{i}", sheet, Sprites + i * BytesPerSprite, EmblemPalette)).ToArray();
        var entrance = ReadEntrance(sheet, sword);
        var afterIntro = ReadIntroCues();
        var atOnce = CuesOf(ReadTimeline(TitleCues));
        var lightFrames = LightFrames(atOnce);
        if (lightFrames != LightFrames(afterIntro))
        {
            throw new RomException("The light of the title lasts something else when the intro is skipped.");
        }

        var letters = ReadLetters(japanese, "", ReadLightPlaces(lightFrames, translated: null));
        var translation = english is null ? null : ReadLetters(english, "-english", ReadLightPlaces(lightFrames, english));
        var data = new TitleData(
            [.. _images.Keys], background, strokes, sword, letters, translation, ReadShadowSteps(), entrance, ReadExit(), ReadFade(FadeIn), ReadFade(FadeOut),
            afterIntro, atOnce);
        return new ExtractedTitle(data, new Dictionary<string, Image>(_images));

        static int LightFrames(TitleCue[] cues) =>
            cues.Single(cue => cue.What == TitleEvent.Shadow).At - cues.Single(cue => cue.What == TitleEvent.Light).At;
    }

    private TitlePart ReadBackground()
    {
        var sheet = new TileSheet().Add(0, Decompressor.Decompress(japanese, BackgroundTiles, BackgroundTilesUnpacked).AsSpan(0, BackgroundTilesSize));
        var colors = Decompressor.Decompress(japanese, BackgroundColors, BackgroundColorsSize);
        for (var palette = 0; palette < BackgroundPalettes; palette++)
        {
            sheet.Color(palette, 0, colors.AsSpan(palette * TileGraphics.BytesPerPalette, TileGraphics.BytesPerPalette));
        }

        var map = ReadMap(japanese, BackgroundMap, MapSize);
        return Add("background", sheet.Draw(Columns, map[(BackgroundTop * Columns)..]), 0, 0);
    }

    /// <summary>Reads the group of sprites that a definition shows: a script, a list of groups, a place, and what it adds to their tiles and palettes.</summary>
    private TitlePart ReadSprite(string name, TileSheet sheet, int address, int palette)
    {
        var script = japanese.Pointer(address);
        var groups = script & 0xFF0000 | japanese.Word(address + 3);
        var added = japanese.Word(address + 11);
        // The script shows one group, and then goes back to it.
        if (japanese.Byte(script) == 0 || japanese.Word(script + 2) != 0x0180 || japanese.Word(address + 9) != 0 || (added & ~0x0E00) != 0)
        {
            throw new RomException($"The part of the title at ${address:X6} moves in an unknown way.");
        }

        var group = groups + japanese.Word(groups + (japanese.Byte(script) - 1) * 2);
        var sprites = Sprite.Read(japanese, group).Select(sprite => sprite with { Entry = sprite.Entry | (added >> 9) << 10 }).ToArray();
        if (sprites.Any(sprite => (sprite.Entry >> 10 & 7) != palette))
        {
            throw new RomException($"The part of the title at ${address:X6} has an unknown palette.");
        }

        var (x, y) = ReadPlace(address + 5);
        return Add(name, Sprite.Draw(sheet, sprites), x + sprites.Min(sprite => sprite.X), y + sprites.Min(sprite => sprite.Y));
    }

    private ScreenPoint ReadPlace(int address) => new((japanese.Word(address) & 0x1FF ^ 0x100) - 0x100, japanese.Word(address + 2));

    private TitleEntrance ReadEntrance(TileSheet sheet, TitlePart sword)
    {
        var trail = ReadSprite("sword-trail", sheet, SwordTrail, SwordPalette);
        var (from, to) = (ReadPlace(FlyingSword + 5), ReadPlace(Sprites + 5));
        var offset = new ScreenPoint(sword.X - to.X, sword.Y - to.Y);
        var trailFrom = ReadPlace(SwordTrail + 5);
        if (from != trailFrom)
        {
            throw new RomException("What the sword of the title leaves behind does not start with it.");
        }

        // The script and the list of groups.
        const int picture = 5;
        if (!japanese.Bytes(FlyingSword, picture).SequenceEqual(japanese.Bytes(Sprites, picture)))
        {
            throw new RomException("The sword of the title has another picture while it flies.");
        }

        // The console counts from a place to the right of the screen, which is also to its left.
        var path = new List<ScreenPoint> { new(from.X + offset.X, from.Y + offset.Y) };
        for (var address = SwordSteps; japanese.Byte(address) != SwordStepsEnd; address += 2)
        {
            path.Add(new ScreenPoint(path[^1].X + japanese.Byte(address), path[^1].Y + japanese.Byte(address + 1)));
            if (path.Count > MostSwordSteps)
            {
                throw new RomException("The sword of the title never stops.");
            }
        }

        if (path[^1] != new ScreenPoint(sword.X, sword.Y))
        {
            throw new RomException($"The sword of the title stops at {path[^1]} instead of its place.");
        }

        var trailDelay = Number(japanese, TrailDelay, LoadA);
        if (trailDelay < 2 || trailDelay * TrailCount > KeptPlaces)
        {
            throw new RomException($"What the sword of the title leaves behind is {trailDelay} frames late, which is unknown.");
        }

        var dimmed = japanese.Word(SeaColors) >> 1 & 0x3DEF;
        return new TitleEntrance(
            ReadColorFade(LettersFade, ToColors, NamePalette * TileGraphics.ColorsPerPalette + 1, ShownColors, NameColors),
            ReadColorFade(FlashFade, ToColors, NamePalette * TileGraphics.ColorsPerPalette + 1, ShownColors, NameColors),
            Ticks(FallHeight, LoadA),
            Ticks(FallTicks, CompareA),
            new TitleColor(dimmed & 0x1F, dimmed >> 5 & 0x1F, dimmed >> 10 & 0x1F),
            ReadColorFade(SubtitleFade, ToColors, SubtitlePalette * TileGraphics.ColorsPerPalette + 1, ShownColors, SubtitleColors),
            // It is in how the code copies the columns: two more from each side in each frame.
            BackgroundStep: 2 * Tile,
            [.. path],
            trail with { X = trail.X - trailFrom.X + to.X, Y = trail.Y - trailFrom.Y + to.Y },
            // It keeps the last places, and counts from the one that it has just kept.
            [.. Enumerable.Range(1, TrailCount).Select(i => i * trailDelay - 1)]);
    }

    private TitleLetters ReadLetters(Rom rom, string suffix, ScreenPoint[] lightPlaces)
    {
        var sheet = new TileSheet().Add(0, Decompressor.Decompress(rom, AddressIn(rom, LettersTiles), LettersTilesSize))
            .Color(NamePalette, 1, Colors(NameColors, ShownColors)).Color(SubtitlePalette, 1, Colors(SubtitleColors, ShownColors))
            .Color(CopyrightPalette, 1, Colors(CopyrightColors, CopyrightColorCount))
            // The empty tiles use this one, which has the colors of the light.
            .Color(0, 0, []);
        var map = ReadMap(rom, AddressIn(rom, LettersMap), MapSize);

        // The part of each tile: the subtitle, the copyright and the trade mark, in the order in which they are loaded. The rest is the name.
        var parts = new int[map.Length];
        for (var part = 1; part <= 3; part++)
        {
            var entry = LettersParts + (part - 1) * 8;
            var (first, length) = (rom.Pointer(entry + 1) - LettersInMemory, rom.Word(entry + 6));
            if (rom.Byte(entry) != 2 || first < 0 || first + length > MapSize || first % 2 != 0 || length % 2 != 0)
            {
                throw new RomException($"The part of the letters of the title at ${entry:X6} is unknown.");
            }

            for (var i = first / 2; i < (first + length) / 2; i++)
            {
                // The lines of the English subtitle also have the end of a letter of the name.
                parts[i] = part == 1 && (map[i] >> 10 & 7) != SubtitlePalette ? 0 : part;
            }
        }

        var small = SmallSheet(rom);
        return new TitleLetters(
            Part("name", 0), Part("subtitle", 1), Part("trade-mark", 3), Part("copyright", 2),
            ReadShadows(rom, small, suffix), AddLight(rom, small, suffix), lightPlaces);

        TitlePart Part(string name, int number)
        {
            // An empty tile takes the place of what belongs to the others.
            var empty = map[0];
            return AddCut(name + suffix, sheet.Draw(Columns, [.. map.Select((entry, i) => parts[i] == number ? entry : empty)]));
        }
    }

    /// <summary>The graphics of the light and the shadow, which have four colors per palette. The first one of each does not show.</summary>
    private TileSheet SmallSheet(Rom rom)
    {
        const int bytesPerTile = TileGraphics.BytesPerTile / 2;
        var packed = Decompressor.Decompress(rom, AddressIn(rom, EffectTiles), EffectTilesSize);
        var tiles = new byte[packed.Length * 2];
        for (var i = 0; i < packed.Length; i += bytesPerTile)
        {
            packed.AsSpan(i, bytesPerTile).CopyTo(tiles.AsSpan(i * 2));
        }

        var sheet = new TileSheet().Add(0, new byte[FirstEffectTile * TileGraphics.BytesPerTile]).Add(FirstEffectTile, tiles);
        byte[] colors = [0, 0, .. Colors(LightColors, LightColorCount), .. Colors(ShadowColors, ShadowColorCount)];
        for (var palette = 0; palette * ColorsPerSmallPalette * BytesPerColor < colors.Length; palette++)
        {
            sheet.Color(palette, 0, colors.AsSpan(palette * ColorsPerSmallPalette * BytesPerColor, ColorsPerSmallPalette * BytesPerColor));
        }

        return sheet;
    }

    private string AddLight(Rom rom, TileSheet sheet, string suffix)
    {
        // Two maps, one next to the other.
        var map = ReadMap(rom, AddressIn(rom, LightMap), LightMapSize);
        var image = new Image(2 * Columns * Tile, Columns * Tile);
        Sprite.Paste(sheet.Draw(Columns, map[..(map.Length / 2)]), image, 0, 0);
        Sprite.Paste(sheet.Draw(Columns, map[(map.Length / 2)..]), image, Columns * Tile, 0);
        return Add("light" + suffix, image, 0, 0).Picture;
    }

    /// <summary>The shadow, and that of the Japanese trade mark, which has one of the colors of the light and so stays the same.</summary>
    private TitleShadow[] ReadShadows(Rom rom, TileSheet sheet, string suffix)
    {
        var map = ReadMap(rom, AddressIn(rom, ShadowMap), MapSize);
        var drawn = sheet.Draw(Columns, map);
        var shadows = new List<TitleShadow>();
        foreach (var (name, palette, color, level) in new[]
        {
            ("shadow", ShadowPalette, ShadowColors, (int?)null),
            ("shadow-trade-mark", 0, LightColors, japanese.Word(LightColors) & 0x1F),
        })
        {
            var expected = TileGraphics.ReadColor(Colors(color, 1));
            var shadow = new Image(drawn.Width, drawn.Height);
            var count = 0;
            for (var i = 0; i < shadow.Width * shadow.Height; i++)
            {
                var (y, x) = Math.DivRem(i, shadow.Width);
                if (drawn[x, y].Alpha == 0 || (map[y / Tile * Columns + x / Tile] >> 10 & 7) != palette)
                {
                    continue;
                }

                if (drawn[x, y] != expected || !IsGray(japanese.Word(color)))
                {
                    throw new RomException($"The shadow of the title has another color at {x}, {y}.");
                }

                (shadow[x, y], drawn[x, y]) = (new Rgba(0, 0, 0, byte.MaxValue), default);
                count++;
            }

            if (count > 0)
            {
                var part = AddCut(name + suffix, shadow);
                shadows.Add(new TitleShadow(part.Picture, part.X, part.Y, level));
            }
        }

        return Enumerable.Range(0, drawn.Width * drawn.Height).All(i => drawn[i % drawn.Width, i / drawn.Width].Alpha == 0)
            ? [.. shadows]
            : throw new RomException("The shadow of the title has an unknown palette.");
    }

    private static bool IsGray(int color) => (color & 0x1F) == (color >> 5 & 0x1F) && (color & 0x1F) == (color >> 10 & 0x1F);

    /// <summary>
    /// The console says how much the screen moves over the picture, so the picture goes the other way. The light would go on for longer, but
    /// the shadow takes its place.
    /// </summary>
    /// <param name="translated">The English ROM, or null for the light of the Japanese one, which only moves to one side.</param>
    private ScreenPoint[] ReadLightPlaces(int frames, Rom? translated)
    {
        const int width = 2 * Columns * Tile;
        const int height = Columns * Tile;
        var step = Number(japanese, LightStep, Subtract);
        var (x, y) = (Number(japanese, LightStart, LoadA), 0);
        var end = Number(japanese, LightEnd, CompareA);
        var (at, to, down) = (-1, 0, 0);
        if (translated is not null)
        {
            if (translated.Byte(LightStep - 3) != Jump || translated.Pointer(LightStep - 2) != EnglishLight)
            {
                throw new RomException("The light of the English title moves in an unknown way. Check that the ROM is Project Naga.");
            }

            // It subtracts, compares, and when it gets there, changes both places.
            step = Number(translated, EnglishLight + 3, Subtract);
            at = Number(translated, EnglishLight + 6, CompareA);
            down = Number(translated, EnglishLight + 11, LoadA) % height;
            to = Number(translated, EnglishLight + 17, LoadA);
        }

        var places = new List<ScreenPoint>();
        while (places.Count < frames)
        {
            x -= step;
            (x, y) = x == at ? (to, down) : (x, y);
            x = (x + width) % width;
            if (x == end)
            {
                throw new RomException("The light of the title ends before the shadow appears.");
            }

            places.Add(new ScreenPoint(-x, -y));
        }

        return [.. places];
    }

    private TitleShadowStep[] ReadShadowSteps()
    {
        var frames = Ticks(ShadowFrames, LoadA);
        var (down, right) = (Ticks(ShadowTicksDown, CompareA), Ticks(ShadowTicksRight, CompareA));
        var first = Number(japanese, FirstShadowColor, LoadA);
        ReadColorFade(ShadowFade, ToColors, ShadowPalette * ColorsPerSmallPalette + 1, 1, ShadowColors, ticks: 1);
        var last = japanese.Word(ShadowColors);
        if (!IsGray(first) || !IsGray(last))
        {
            throw new RomException("The shadow of the title is not gray.");
        }

        var (from, to) = (first & 0x1F, last & 0x1F);
        return [.. Enumerable.Range(1, Math.Max(frames, Math.Abs(from - to))).Select(i => new TitleShadowStep(
            Math.Min(i, frames) / right, Math.Min(i, frames) / down, from < to ? Math.Min(to, from + i) : Math.Max(to, from - i)))];
    }

    private TitleExit ReadExit()
    {
        // From the second palette on, which is the first one that the letters use.
        var letters = ReadColorFade(ExitLetters, ToBlack, TileGraphics.ColorsPerPalette + 1, 0x38, colors: null);
        var sword = ReadColorFade(ExitSword, ToBlack, FirstSpriteColor + SwordPalette * TileGraphics.ColorsPerPalette + 1, ShownColors, colors: null);
        var emblem = ReadColorFade(ExitEmblem, ToBlack, FirstSpriteColor + EmblemPalette * TileGraphics.ColorsPerPalette + 1, ShownColors, colors: null);
        var timeline = ReadTimeline(ExitCues);
        return sword == emblem && timeline.SelectMany(entry => entry.Routines).SequenceEqual(ExitRoutines)
            ? new TitleExit(letters, sword, timeline[^1].Frame)
            : throw new RomException("The title goes away in an unknown way.");
    }

    /// <summary>Returns how many frames each step of a change of colors takes, after checking what it changes.</summary>
    private int ReadColorFade(int address, int how, int firstColor, int count, int? colors, int? ticks = null)
    {
        var actual = japanese.Byte(address + 4) + 1;
        return japanese.Byte(address + 1) == how && japanese.Byte(address + 2) == firstColor && japanese.Byte(address + 3) == count
            && (colors is null || japanese.Pointer(address + 5) == colors) && (ticks is null || ticks == actual) && actual < 60
            ? actual
            : throw new RomException($"The colors of the title change in an unknown way at ${address:X6}.");
    }

    private int[] ReadFade(int address)
    {
        var levels = new List<int>();
        for (; japanese.Byte(address) != EndOfFade; address++)
        {
            var level = japanese.Byte(address);
            if (level is > TitleData.Brightest and not NoPicture || levels.Count == MostFadeFrames)
            {
                throw new RomException($"The fade of the title has the unknown brightness ${level:X2} at ${address:X6}.");
            }

            levels.Add(level == NoPicture ? 0 : level);
        }

        return [.. levels];
    }

    /// <summary>
    /// Reads the frame of each entry of a list, and the routines that it calls. The original runs one entry per frame at most, so one that
    /// comes after a later one waits for it.
    /// </summary>
    private List<(int Frame, int[] Routines)> ReadTimeline(int address)
    {
        const int endOfList = 0xFFFF;
        const int endOfEntry = 0xFF;
        var entries = new List<(int Frame, int[] Routines)>();
        for (; japanese.Word(address) != endOfList; address++)
        {
            var frame = Math.Max(entries.Count > 0 ? entries[^1].Frame + 1 : 0, japanese.Word(address));
            var routines = new List<int>();
            for (address += 2; japanese.Byte(address) != endOfEntry; address += 4)
            {
                var (place, routine) = (japanese.Byte(address), japanese.Pointer(address + 1));
                // Those of the scenes of the intro are not known.
                var isKnown = Cues.ContainsKey(routine) || routine == PlayLastSong || ExitRoutines.Contains(routine);
                if (Places.TryGetValue(routine, out var expected) ? place != expected : isKnown && place < CalledOnce)
                {
                    throw new RomException($"The title calls the routine ${routine:X6} in the unknown way ${place:X2} at ${address:X6}.");
                }

                routines.Add(routine);
            }

            entries.Add((frame, [.. routines]));
        }

        return entries.Count > 0 ? entries : throw new RomException($"The list of cues at ${address:X6} is empty.");
    }

    /// <summary>What happens from the last scene of the intro on, and the song that starts before it. The rest of the intro is of its scenes.</summary>
    private TitleCue[] ReadIntroCues()
    {
        var timeline = ReadTimeline(IntroCues);
        var last = timeline.FindIndex(entry => entry.Routines.Contains(SetUpLastScene));
        var songs = timeline.Take(Math.Max(last, 0)).Where(entry => entry.Routines.Contains(PlayLastSong)).ToArray();
        return songs.Length == 1
            ? [new TitleCue(0, TitleEvent.IntroSong), new TitleCue(songs[0].Frame, TitleEvent.LastSong), .. CuesOf(timeline.Skip(last))]
            : throw new RomException("The intro does not have its last song once before its last scene.");
    }

    private static TitleCue[] CuesOf(IEnumerable<(int Frame, int[] Routines)> timeline)
    {
        var cues = new List<TitleCue>();
        foreach (var (frame, routines) in timeline)
        {
            foreach (var routine in routines)
            {
                if (!Cues.TryGetValue(routine, out var what))
                {
                    throw new RomException($"The title calls the unknown routine ${routine:X6} in frame {frame}.");
                }

                // The last parts of the letters are loaded with the light. When the intro is skipped, they are there from the start.
                if (what == TitleEvent.Light && routines.Count(other => other == Load) == 2)
                {
                    cues.Add(new TitleCue(frame, TitleEvent.Marks));
                }

                if (what is { } cue)
                {
                    cues.Add(new TitleCue(frame, cue));
                }
            }
        }

        return [.. cues];
    }

    // The instructions of the console whose number is read.
    private const byte LoadA = 0xA9;
    private const byte CompareA = 0xC9;
    private const byte Subtract = 0xE9;
    private const byte Jump = 0x5C;

    /// <summary>Reads a time or a distance, which cannot be nothing.</summary>
    private int Ticks(int address, byte instruction) =>
        Number(japanese, address, instruction) is var ticks and > 0 and < 256
            ? ticks
            : throw new RomException($"The title moves for an unknown time or distance at ${address:X6}.");

    private static int Number(Rom rom, int address, byte instruction) =>
        rom.Byte(address) == instruction
            ? rom.Word(address + 1)
            : throw new RomException($"The title has another instruction at ${address:X6}: ${rom.Byte(address):X2}.");

    /// <summary>Reads the address that three instructions give to the decompressor.</summary>
    private static int AddressIn(Rom rom, int address)
    {
        const byte loadX = 0xA2;
        const int bank = 5;
        return rom.Byte(address) == loadX && rom.Byte(address + bank) == LoadA
            ? rom.Word(address + 1) | rom.Byte(address + bank + 1) << 16
            : throw new RomException($"The graphics of the title are not loaded at ${address:X6}.");
    }

    private ReadOnlySpan<byte> Colors(int address, int count) => japanese.Bytes(address, count * BytesPerColor);

    private static int[] ReadMap(Rom rom, int address, int size)
    {
        var bytes = Decompressor.Decompress(rom, address, size);
        return [.. Enumerable.Range(0, size / 2).Select(i => (int)BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i * 2)))];
    }

    /// <summary>Adds the tiles that have something.</summary>
    private TitlePart AddCut(string name, Image image)
    {
        var (left, top, right, bottom) = (image.Width, image.Height, 0, 0);
        for (var i = 0; i < image.Width * image.Height; i++)
        {
            var (y, x) = Math.DivRem(i, image.Width);
            if (image[x, y].Alpha > 0)
            {
                (left, top) = (Math.Min(left, x / Tile * Tile), Math.Min(top, y / Tile * Tile));
                (right, bottom) = (Math.Max(right, (x / Tile + 1) * Tile), Math.Max(bottom, (y / Tile + 1) * Tile));
            }
        }

        if (right == 0)
        {
            throw new RomException($"The part {name} of the title is empty.");
        }

        var cut = new Image(right - left, bottom - top);
        for (var i = 0; i < cut.Width * cut.Height; i++)
        {
            var (y, x) = Math.DivRem(i, cut.Width);
            cut[x, y] = image[left + x, top + y];
        }

        return Add(name, cut, left, top);
    }

    private TitlePart Add(string name, Image image, int x, int y)
    {
        _images.Add(name, image);
        return new TitlePart(name, x, y);
    }
}
