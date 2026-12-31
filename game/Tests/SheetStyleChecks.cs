using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The full screens of the original, and the sheet of a unit, which is on one of them.</summary>
public partial class InputCheck
{
    /// <summary>At the original's size nothing changes, and at another one each picture only repeats what it can.</summary>
    private async Task CheckScreenPictures()
    {
        await OpenGame();
        var pictures = Screens.Style!.Screens;
        var folder = Path.Combine(DataFolder, "screens");
        var data = ScreenData.Load(folder);
        var size = new Vector2I(ScreenData.Width, ScreenData.Height);
        foreach (var screen in data.Screens)
        {
            using var expected = AsInOriginal(screen);
            foreach (var layout in new[] { ScreenLayout.Whole, ScreenLayout.Drawing })
            {
                using var same = pictures.Compose(screen, size, layout);
                Check(same.GetData().AsSpan().SequenceEqual(expected.GetData()), $"{screen.Name} is not as in the original");
            }

            // Without deforming it, a drawing is in the middle, and black around.
            using var drawing = pictures.Compose(screen, new Vector2I(400, 300), ScreenLayout.Drawing);
            using var middle = drawing.GetRegion(new Rect2I((400 - size.X) / 2, (300 - size.Y) / 2, size.X, size.Y));
            Check(middle.GetData().AsSpan().SequenceEqual(expected.GetData()), $"{screen.Name} is not in the middle");
            Check(
                Enumerable.Range(0, 400 * 300).All(i => new Rect2I((400 - size.X) / 2, (300 - size.Y) / 2, size.X, size.Y).HasPoint(new(i % 400, i / 400))
                    || drawing.GetPixel(i % 400, i / 400) == Colors.Black),
                $"{screen.Name} goes out of the middle");
        }

        // Its corners stay as they are, and the line of the middle goes where it is asked. Each line only has colors of its own.
        var header = data.Screens.Single(screen => screen.Name == "sheet") with { Shade = [] };
        foreach (var (wide, pin) in new[] { (new Vector2I(426, 240), 230), (new Vector2I(560, 240), 230), (new Vector2I(427, 320), 199), (new Vector2I(300, 195), 141) })
        {
            using var before = pictures.Compose(header, size, ScreenLayout.Whole);
            using var after = pictures.Compose(header, wide, new([new(124, pin, "sheet-body")], [new(88, 80)]));
            foreach (var y in Enumerable.Range(0, 80))
            {
                var from = y < 40 ? y : 88 - 80 + y;
                Check(Enumerable.Range(0, 8).All(x => after.GetPixel(x, y) == before.GetPixel(x, from)
                    && after.GetPixel(wide.X - 1 - x, y) == before.GetPixel(size.X - 1 - x, from)) || y is > 7 and < 72, $"The edge changes in the line {y} of {wide}");
            }

            foreach (var x in Enumerable.Range(-3, 7))
            {
                Check(after.GetPixel(pin + x, 150) == before.GetPixel(124 + x, before.GetHeight() - 50)
                    || x is < 0 or > 1, $"The line of the middle is not at {pin} in {wide}");
            }

            Check(
                Enumerable.Range(0, wide.X * wide.Y).All(i => after.GetPixel(i % wide.X, i / wide.X) is var color
                    && (color != Colors.Black || i / wide.X < 100 || i % wide.X < 8 || i % wide.X >= wide.X - 8 || i / wide.X >= wide.Y - 8)),
                $"There is a hole in {wide}");
        }

        // The shade gets darker down to the end, without a jump, and the shadow of the header keeps its three lines.
        var body = data.Screens.Single(screen => screen.Name == "sheet") with { Layers = [new("menu-paper", 0, 0, true)] };
        using var light = pictures.Compose(body with { Shade = [] }, new Vector2I(256, 320), new([], [new(88, 80)]));
        using var dark = pictures.Compose(body, new Vector2I(256, 320), new([], [new(88, 80)]));
        var levels = Enumerable.Range(0, 320).Select(y => Mathf.RoundToInt((light.GetPixel(60, y).R - dark.GetPixel(60, y).R) * WindowShade.Darkest)).ToArray();
        Check(levels[80..83].SequenceEqual([8, 6, 4]) && levels[83] == 2 && levels[319] == 9 && levels[0] == 0, $"The shade is {string.Join(",", levels)}");
        Check(Enumerable.Range(84, 235).All(y => levels[y] - levels[y - 1] is 0 or 1) && Enumerable.Range(1, 79).All(y => levels[y] - levels[y - 1] is 0 or 1));

        // Those of Baldr, whose major one never pauses, and its small one does.
        var baldr = data.Bloodlines.Single(mark => mark.Bloodline == HolyBloodline.Baldr);
        var glints = BloodWheel.GlintsOf(baldr, isMajor: true);
        Check(glints.Select(glint => (glint.Name, glint.Ticks, glint.Pause)).SequenceEqual([("blood-glint-major", 7, 7), ("blood-glint", 11, 25)]));
        Check(BloodWheel.GlintsOf(baldr, isMajor: false).Single().Name == "blood-glint");
        // What the sheet cuts out of the picture of the wheel is where the glints go.
        Check(data.Screens.Single(screen => screen.Name == "blood").Layers.Single(layer => layer.Picture == "blood-wheel").Y == BloodWheel.Top - BloodWheel.PictureTop);
        // The first picture of a glint is the longest, and the last to be seen.
        Check(Enumerable.Range(0, 60).Select(time => BloodWheel.PictureAt(time, 10, 20)).SequenceEqual(
            Enumerable.Range(0, 60).Select(time => (time % 50) switch { < 10 => 1, < 20 => 2, < 30 => 3, _ => 0 })));

        Image AsInOriginal(Screen screen)
        {
            var image = Image.CreateEmpty(size.X, size.Y, false, Image.Format.Rgba8);
            image.Fill(Colors.Black);
            var shade = screen.Shade.SelectMany(band => Enumerable.Repeat(band, band.Lines)).ToArray();
            foreach (var layer in screen.Layers)
            {
                using var picture = Image.LoadFromFile(ScreenData.PictureFile(folder, layer.Picture));
                for (var y = 0; y < Math.Min(layer.Lines ?? picture.GetHeight(), size.Y - layer.Y); y++)
                {
                    for (var x = 0; x < picture.GetWidth() && x + layer.X < size.X; x++)
                    {
                        var color = picture.GetPixel(x, y);
                        if (color.A > 0)
                        {
                            var band = layer.IsShaded && shade.Length > 0 ? shade[y + layer.Y] : new ShadeBand(1, 0, 0, 0);
                            image.SetPixel(x + layer.X, y + layer.Y, Color.Color8(Less(color.R8, band.Red), Less(color.G8, band.Green), Less(color.B8, band.Blue)));
                        }
                    }
                }
            }

            return image;

            static byte Less(int channel, int level) => (byte)Math.Max(0, channel - Mathf.RoundToInt(level * 255f / WindowShade.Darkest));
        }
    }

    /// <summary>In every size and in both languages, nothing of the sheet is cut or goes out of its frame, also with all that a unit can have.</summary>
    private async Task CheckSheetFits()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        var english = _map.Battle.State;
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await Frames(3);
            foreach (var isJapanese in new[] { false, true })
            {
                var state = WithEverything(english);
                Restart(isJapanese ? InJapanese(state) : state);
                foreach (var tile in new[] { Sigurd, new Vector2I(59, 12), new Vector2I(33, 25), new Vector2I(33, 23) })
                {
                    await keyboard.OpenSheet(tile);
                    await CheckSheetPlaces($"{tile} in {size}, {(isJapanese ? "Japanese" : "English")}");
                    await keyboard.CloseSheet();
                }
            }
        }

        // With every item of the game, also in a window smaller than a phone's. Those of Japanese are higher.
        var items = GameData.Load(DataFolder).Items;
        foreach (var size in new Vector2I[] { new(640, 360), new(844, 390), new(1280, 720) })
        {
            GetWindow().Size = size;
            await Frames(3);
            foreach (var isJapanese in new[] { false, true })
            {
                foreach (var group in items.Chunk(8))
                {
                    var state = english.With(english.Unit(0) with { Inventory = [.. group.Select(item => new InventoryItem(isJapanese ? item with { EnglishDescription = null } : item, item.Durability))] });
                    Restart(isJapanese ? InJapanese(state) : state);
                    await keyboard.OpenSheet(Sigurd);
                    foreach (var item in group)
                    {
                        await CheckSheetPlaces($"{item.EnglishName} in {size}, {(isJapanese ? "Japanese" : "English")}");
                        Sheet.Move(0, 1);
                    }

                    await keyboard.CloseSheet();
                }
            }
        }

        // With it open, the screen can change its shape. In the smaller ones, each pixel takes more than before, and so do the stars.
        Restart(english.With(english.Unit(0) with { Inventory = [.. Enumerable.Repeat(english.Unit(0).Inventory[0], 8)] }));
        foreach (var size in new Vector2I[] { new(640, 360), new(641, 361), new(800, 360), new(844, 390) })
        {
            GetWindow().Size = new Vector2I(1280, 720);
            await Frames(3);
            await keyboard.OpenSheet(Sigurd);
            GetWindow().Size = size;
            await Frames(3);
            await CheckSheetPlaces($"it changed from 1280 x 720 to {size}");
            await keyboard.CloseSheet();
        }

        Restart(WithEverything(english));
        await keyboard.OpenSheet(Sigurd);
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await Frames(4);
            await CheckSheetPlaces($"it changed to {size}");
            var wheel = Sheet.FindChildren("*", "", true, false).OfType<BloodWheel>().Single();
            // It says the same as the list, so it is the first to go.
            Check(wheel.Visible == (size.X == 2400 || (size.X == 1680 && !_hasControls)), $"The wheel is {(wheel.Visible ? "" : "not ")}seen in {size}");
        }

        await keyboard.CloseSheet();
    }

    private async Task CheckSheetPlaces(string where)
    {
        await Frames(3);
        var screen = ScreenNow;
        Check(Sheet.GetGlobalRect() == screen, $"The sheet takes {Sheet.GetGlobalRect()} of {screen}: {where}");
        if (Sheet.GetGlobalRect() != screen) { var o = Sheet.Dbg; foreach (var c in o.FindChildren("*", "Control", true, false).Cast<Control>().Prepend(o)) GD.Print($"DBG {c.GetClass()} {c.Size} min {c.GetCombinedMinimumSize()} {(c as Label)?.Text}"); }
        var edge = 8 * PixelGrid.UnitOf(Sheet);
        var margins = Sheet.GetChildren().OfType<VBoxContainer>().Single().GetChildren().Cast<MarginContainer>().ToArray();
        Check(margins.Length == 2);
        foreach (var label in LabelsIn(Sheet))
        {
            var text = label.GetGlobalRect();
            var part = margins.Single(margin => margin.IsAncestorOf(label)).GetGlobalRect();
            var inside = part.GrowIndividual(-edge, part.Position.Y == 0 ? -edge : 0, -edge, -edge).Grow(0.5f);
            Check(inside.Encloses(text), $"\"{label.Text}\" takes {text}, out of {inside}: {where}");
            Check(label.Size.X >= label.GetMinimumSize().X - 0.01f && label.Size.Y >= label.GetMinimumSize().Y - 0.01f, $"\"{label.Text}\" is cut: {where}");
            var over = LabelsIn(Sheet).Where(other => other != label && other.Text != "" && label.Text != "").FirstOrDefault(other => other.GetGlobalRect().Grow(-1).Intersects(text.Grow(-1)));
            Check(over is null, $"\"{label.Text}\" is over \"{over?.Text}\": {where}");
        }
    }

    /// <summary>Each unit has its portrait, whole and without deforming it, and from one to another nothing else moves.</summary>
    private async Task CheckSheetPortraits()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        var folder = UnitPortrait.FolderOf(DataFolder);
        var before = GetWindow().Size;
        var chapter = ChapterData.Load(Path.Combine(DataFolder, "chapters", "prologue.json"));
        // Those of the last list come in the events.
        foreach (var id in chapter.StartingUnits.Concat(chapter.ArrivingUnits).Select(unit => unit.CharacterId).Concat([5, 6, 10, 14, 17, 260]).Distinct())
        {
            using var picture = Image.LoadFromFile(Path.Combine(folder, $"{id}.png"));
            Check(picture.GetSize() == new Vector2I(48, 64), $"The portrait of character {id} measures {picture.GetSize()}");
        }

        const int WithoutPortrait = 9;
        Check(!File.Exists(Path.Combine(folder, $"{WithoutPortrait}.png")));
        var arden = state.Unit(ArdenId);
        var without = state.With(arden with { Character = arden.Character with { Id = WithoutPortrait } });
        var ardensTile = new Vector2I(60, 10);
        foreach (var (size, scale) in new (Vector2I, int)[]
            {
                (new(1280, 720), 3), (new(1680, 720), 3), (new(1600, 900), 4), (new(1024, 768), 2), (new(2400, 1080), 4), (new(844, 390), 2),
                // Taller than this, the rest would not fit.
                (new(640, 360), 1), (new(800, 360), 1),
            })
        {
            GetWindow().Size = size;
            await Frames(3);
            string? places = null;
            foreach (var (tile, character) in new[]
                {
                    (Sigurd, 1), (ardensTile, 4), (new Vector2I(33, 23), 7), (new Vector2I(33, 25), 77), (new Vector2I(51, 14), 69), (ardensTile, WithoutPortrait),
                })
            {
                var hasPortrait = character != WithoutPortrait;
                Restart(hasPortrait ? state : without);
                await keyboard.OpenSheet(tile);
                await Frames(3);
                var where = $"{tile} in {size}{(hasPortrait ? "" : ", without a portrait")}";
                var portrait = PartOf<UnitPortrait>();
                Check(portrait.HasPicture == hasPortrait && portrait.Picture is not null == hasPortrait, $"There is {(hasPortrait ? "no" : "a")} portrait: {where}");
                if (portrait.Picture is { } shown)
                {
                    using var seen = shown.GetImage();
                    using var own = Image.LoadFromFile(Path.Combine(folder, $"{character}.png"));
                    Check(seen.GetFormat() == own.GetFormat() && seen.GetData().AsSpan().SequenceEqual(own.GetData()), $"The portrait is not the one of character {character}: {where}");
                }

                var toScreen = GetViewport().GetFinalTransform() * portrait.GetGlobalTransformWithCanvas();
                var taken = portrait.Size * toScreen.Scale;
                Check((taken - new Vector2(48, 64) * scale).Length() < 0.1f, $"The portrait takes {taken}: {where}");
                // Inside the frame, whose first pixels without anything start here.
                var edge = 7 * PixelGrid.UnitOf(Sheet);
                var body = Sheet.GetChildren().OfType<VBoxContainer>().Single().GetChild<Control>(1).GetGlobalRect();
                var inside = new Rect2(edge, edge, body.Size.X - 2 * edge, body.Position.Y - 2 * edge);
                Check(inside.Encloses(portrait.GetGlobalRect()), $"The portrait takes {portrait.GetGlobalRect()}, out of {inside}: {where}");
                var (figure, face) = (PartOf<UnitFigure>().GetGlobalRect(), portrait.GetGlobalRect());
                Check(hasPortrait ? figure.Position.X > face.End.X : face.Grow(1).Encloses(figure), $"The unit is at {figure}: {where}");
                if (!hasPortrait)
                {
                    await CheckSheetPlaces(where);
                }

                // Its name is before the class, so that one does move.
                string[] fixedNames = ["Level", "Experience", "HP", "Status", "Might", "Hit", "Range", "Avoid", "Strength", "Movement", "Skills"];
                var now = string.Join(" ", LabelsIn(Sheet).Where(label => fixedNames.Contains(label.Text)).Select(label => $"{label.Text} {label.GetGlobalRect().Position}"));
                Check((places ??= now) == now, $"The values move from {places} to {now}: {where}");
                var movement = LabelsIn(Sheet).Single(label => label.Text == "Movement").GetGlobalRect();
                var details = Sheet.DetailsPlace.GetParent<Control>().GetGlobalRect();
                Check(movement.End.Y <= details.Position.Y - 4, $"The last value ends at {movement.End.Y}, and what is under it starts at {details.Position.Y}: {where}");
                await keyboard.CloseSheet();
            }
        }

        Restart(state);
        GetWindow().Size = before;
        await Frames(3);

        T PartOf<T>() => Sheet.FindChildren("*", "", true, false).OfType<T>().Single();
    }

    /// <summary>From one item to another, each value stays in its place.</summary>
    private async Task CheckItemValuesInPlace()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        var sigurd = state.Unit(0);
        var items = GameData.Load(DataFolder).Items.Where(item => item.Weapon is not null).ToArray();
        Dictionary<string, float> places = [];
        HashSet<float> heights = [];
        HashSet<string> texts = [];
        foreach (var group in items.Chunk(8))
        {
            Restart(state.With(sigurd with { Inventory = [.. group.Select((item, i) => new InventoryItem(item, item.Durability) { Kills = i * 20 })] }));
            await keyboard.OpenSheet(Sigurd);
            for (var i = 0; i < group.Length; i++)
            {
                await Frames(2);
                var fields = Sheet.DetailsPlace.GetChildren().OfType<HBoxContainer>().Single().GetChildren().OfType<HBoxContainer>();
                foreach (var field in fields)
                {
                    var (name, value) = (field.GetChild<Label>(0).Text, field.GetChild<Control>(1));
                    // The first one is the type of the weapon.
                    var key = Enum.TryParse<WeaponType>(name, out _) ? "type" : name;
                    var place = value.GetGlobalRect().Position.X;
                    heights.Add(field.GetGlobalRect().GetCenter().Y);
                    texts.Add($"{key} {(value as Label)?.Text}");
                    Check(places.TryAdd(key, place) || places[key] == place, $"The value of {key} moves to {place} with {group[i].EnglishName}");
                }

                Sheet.Move(0, 1);
            }

            await keyboard.CloseSheet();
        }

        // With and without a description.
        Check(items.Any(item => Names.DescriptionOf(item) is null) && items.Any(item => Names.DescriptionOf(item) is not null));
        Check(heights.Count == 1, $"The values are at the heights {string.Join(", ", heights)}");
        // Those that change their width.
        Check(new[] { "type", "Might", "Hit", "Range", "Weight", "Uses", "Kills" }.All(places.ContainsKey), $"Only {string.Join(", ", places.Keys)}");
        Check(texts.Contains("Weight 3") && texts.Contains("Weight 12") && texts.Contains("Kills 0") && texts.Contains("Kills 140"));
    }

    /// <summary>With both kinds of letters, they can be read on any tone of the background, down to its darkest line.</summary>
    private async Task CheckSheetLetters()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        foreach (var letters in Enum.GetValues<LetterColor>())
        {
            Screens.Style!.UseLetters(letters);
            await keyboard.OpenSheet(Sigurd);
            var pictures = Screens.Style.Screens;
            var layout = Sheet.LayoutNow;
            Check(layout.Shade == (letters == LetterColor.White ? 1 : 0));
            using var paper = pictures.Compose(pictures["sheet"], new Vector2I(426, 240), layout);
            // Inside the frames, and away from the line of the middle and from the shadow of the header.
            var tones = new[] { 40, 200, 390 }.SelectMany(x => Enumerable.Range(x, 20)).SelectMany(x => Enumerable.Range(20, 210).Where(y => y is < 60 or > 100)
                .Select(y => paper.GetPixel(x, y))).Distinct().ToArray();
            CheckContrast(Sheet.Theme, tones, $"{letters}, in the sheet");
            await keyboard.CloseSheet();
        }

        Screens.Style!.UseLetters(LetterColor.White);
    }

    /// <summary>More than any unit of the game has.</summary>
    private static BattleState WithEverything(BattleState state)
    {
        var sigurd = state.Unit(0);
        return state.With(sigurd with
        {
            Inventory = [.. Enumerable.Repeat(sigurd.Inventory[0], 8)],
            Gold = 50000,
            Experience = 99,
            Status = UnitStatus.Freelancer,
            StatusTurnsLeft = 10,
            LoverId = state.Unit(2).Character.Id,
            Class = sigurd.Class with { WeaponRanks = Enum.GetValues<WeaponType>().ToDictionary(type => type, _ => WeaponRank.B) },
            Character = sigurd.Character with
            {
                LeadershipStars = 5,
                Skills = [Skill.Pursuit, Skill.Charm, Skill.Critical, Skill.Miracle, Skill.Renewal, Skill.Paragon, Skill.Bargain],
                HolyBlood = [new HolyBlood(HolyBloodline.Baldr, true), new HolyBlood(HolyBloodline.Njorun, false)],
            },
        });
    }
}
