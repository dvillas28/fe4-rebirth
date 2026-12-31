using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Map;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The look of the conversations and of what a fight shows.</summary>
public partial class InputCheck
{
    /// <summary>In every size, what a fight shows fits in the screen, and the longest names of the game in their windows.</summary>
    private async Task CheckFightWindows()
    {
        var data = GameData.Load(DataFolder);
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await OpenGame();
            foreach (var isJapanese in new[] { false, true })
            {
                var where = $"{size}, {(isJapanese ? "Japanese" : "English")}";
                var name = WidestIn(data.Characters.Select(character => isJapanese ? character.JapaneseName : character.EnglishName));
                var item = WidestIn(data.Items.Select(item => isJapanese ? item.JapaneseName : item.EnglishName));
                (string, int, int, int)[] stats = [("Resistance", 79, 80, 1), ("HP", 80, 80, 0)];
                var level = new LevelWindow(name, 30, stats);
                level.ShowGain(0);
                List<GameWindow> windows =
                [
                    new HpWindow(name, 80, 80, 0),
                    new ExperienceWindow(name, 100, 99),
                    level,
                    new MessageWindow($"{name} raided a village and took 10000 gold"),
                    new MessageWindow($"{item} broke", WindowLook.FightNotice),
                    .. Enum.GetValues<Allegiance>().Select(side => new MessageWindow("Verdane Castle", WindowLook.CastleName, side)),
                    .. Enum.GetValues<Allegiance>().Select(side => new MessageWindow($"{name} took a castle", WindowLook.Menu, side)),
                    .. Enumerable.Range(0, 4).Select(army => new PhaseWindow("Neutral phase", 99, army, (Allegiance)army)),
                ];
                foreach (var window in windows)
                {
                    _map.Interface.AddChild(window);
                    await Frames(2);
                    var what = $"{window.GetType().Name} with \"{LabelsIn(window).First().Text}\", {where}";
                    CheckStyled(window, what);
                    CheckHeight(window, what);
                    if (window is PhaseWindow)
                    {
                        Check(window.Size.X == GetViewport().GetVisibleRect().Size.X, $"The band is {window.Size.X} wide in {what}");
                    }

                    window.Free();
                }
            }
        }

        void CheckHeight(GameWindow window, string where)
        {
            if (((FrameBox)window.GetThemeStylebox("panel")).Height is { } height)
            {
                var pixel = PixelGrid.UnitOf(window);
                Check(Math.Abs(window.Size.Y - height * pixel) <= pixel, $"It is {window.Size.Y / pixel} pixels high, not {height}, in {where}");
            }
        }
    }

    private static string WidestIn(IEnumerable<string?> names) =>
        names.OfType<string>().MaxBy(name => LabelText.FontFor(name).GetStringSize(name, fontSize: WindowStyle.SmallText).X)!;

    /// <summary>
    /// The forecast fits with the longest names, and each value stays where it was with another weapon or another enemy, in its two
    /// places. It also fits if the screen changes its size.
    /// </summary>
    private async Task CheckForecastInPlace(ForecastPlace? only = null)
    {
        var data = GameData.Load(DataFolder);
        var keyboard = new Keyboard(this);
        foreach (var size in StyleSizes)
        {
            foreach (var (place, isJapanese) in new[]
                { (ForecastPlace.Side, false), (ForecastPlace.Side, true), (ForecastPlace.Bottom, false), (ForecastPlace.Bottom, true) }.Where(each => only is null || each.Item1 == only))
            {
                foreach (var showsOutcome in new[] { false, true })
                {
                    GetWindow().Size = size;
                    UseForecast(place, showsOutcome);
                    await OpenGame();
                    PlaceEnemies();
                    WithLongestNames(isJapanese);
                    var where = $"{place}, {(showsOutcome ? "with the outcome" : "without it")}, {size}, {(isJapanese ? "Japanese" : "English")}";
                    await keyboard.Choose(Sigurd);
                    await keyboard.Choose(Woods);
                    await UntilReady();
                    await keyboard.ChooseOption("Attack");
                    await keyboard.Accept();
                    await Frames(2);
                    var before = Values();
                    Check(before.Length == (showsOutcome ? 10 : 8), $"There are {before.Length} values in {where}");
                    CheckForecast(where);
                    var start = PlacesOfForecast;
                    for (var i = 0; i < 4; i++)
                    {
                        // The third weapon is the javelin, which reaches an enemy that no other weapon reaches.
                        var isWeapon = i < 2;
                        var last = RectsOfForecast;
                        await (isWeapon ? keyboard.ChangeWeapon(true) : keyboard.ChangeTarget(true, _map.Cursor.Tile));
                        await Frames(2);
                        var now = Values();
                        // With another enemy, only if they would cover someone.
                        Check(!isWeapon || PlacesOfForecast.SequenceEqual(start), $"The forecast moved from {string.Join(" ", start)} to {string.Join(" ", PlacesOfForecast)} in {where}");
                        Check(
                            RectsOfForecast.SequenceEqual(last) || WhatForecastHides(_map.Cursor.Tile, AttackerTile, last) is not null,
                            $"The forecast moved with the enemy in {where}");
                        Check(
                            now.Zip(before).All(pair => (pair.First - pair.Second).Length() < 0.1f) && now.Length == before.Length,
                            $"The values moved from {string.Join(" ", before)} to {string.Join(" ", now)} in {where}");
                        CheckForecast(where);
                    }

                    GetWindow().Size = new Vector2I(1680, 720);
                    await Frames(3);
                    CheckForecast($"{where}, then wider");
                    GetWindow().Size = size;
                    await Frames(3);
                    CheckForecast($"{where}, and back");
                    if (_font == TextFont.Original)
                    {
                        await CheckForecastAfter(size == new Vector2I(1120, 630) ? new(1280, 720) : new(1120, 630), $"{where}, then");
                    }
                }
            }
        }

        DeleteSettings();

        // The letters have another size there, and the forecast is still in its place with another weapon.
        async Task CheckForecastAfter(Vector2I other, string where)
        {
            GetWindow().Size = other;
            await Frames(3);
            CheckForecast($"{where} {other}");
            var (places, values) = (RectsOfForecast, Values());
            for (var i = 0; i < 2; i++)
            {
                await keyboard.ChangeWeapon(true);
                await Frames(2);
                Check(RectsOfForecast.SequenceEqual(places), $"The forecast moved from {string.Join(" ", places)} to {string.Join(" ", RectsOfForecast)} in {where} {other}");
                Check(Values().SequenceEqual(values), $"The values moved in {where} {other}");
            }
        }

        // In each window, because the two may be together or apart.
        Vector2[] Values() =>
            [.. Forecast.GetChildren().Cast<Control>().SelectMany(window => ValuesIn(window).Select(place => place - window.GlobalPosition))];

        void WithLongestNames(bool isJapanese)
        {
            var names = data.Characters.Select(character => isJapanese ? character.JapaneseName : character.EnglishName);
            var classes = data.Classes.Select(unitClass => isJapanese ? unitClass.JapaneseName : unitClass.EnglishName);
            var items = data.Items.Where(item => item.Weapon is not null).Select(item => isJapanese ? item.JapaneseName : item.EnglishName);
            var (name, className, item) = (WidestIn(names), WidestIn(classes), WidestIn(items));
            var state = _map.Battle.State;
            Restart(state.WithUnits(
            [
                .. state.Units.Select(unit => unit with
                {
                    Level = unit.Army == 1 ? 30 : unit.Level,
                    Character = unit.Character with { EnglishName = name },
                    Class = unit.Class with { EnglishName = className },
                    // The second one is short, to see that nothing moves.
                    Inventory = [.. unit.Inventory.Select((held, i) => held with { Item = held.Item with { EnglishName = i == 1 ? "Bow" : item } })],
                }),
            ]));
        }

        void CheckForecast(string where)
        {
            foreach (var window in Forecast.GetChildren().Cast<GameWindow>())
            {
                CheckStyled(window, where);
            }

            CheckSeen(_map.Cursor.Tile, AttackerTile, where);
        }
    }

    /// <summary>
    /// With both ways to attack, from the four sides, near and from afar, and in several places of the map: the forecast covers
    /// neither of those who fight, and does not move with the weapon.
    /// </summary>
    private async Task CheckForecastSeesBoth()
    {
        var keyboard = new Keyboard(this);
        foreach (var size in new Vector2I[] { new(1600, 900), new(1680, 720), new(844, 390) })
        {
            GetWindow().Size = size;
            foreach (var place in Enum.GetValues<ForecastPlace>())
            {
                UseForecast(place, showsOutcome: true);
                await OpenGame();
                var state = _map.Battle.State;
                var foe = state.UnitAt(new Tile(Barbarian.X, Barbarian.Y))!;
                var sigurd = state.Unit(0) with { Inventory = [.. state.Unit(0).Inventory.Take(2), Weapon("Javelin")] };
                foreach (var target in new Vector2I[] { new(48, 14), new(52, 3), new(15, 28) })
                {
                    foreach (var way in Ways)
                    {
                        foreach (var isDirect in new[] { false, true })
                        {
                            var from = target + way;
                            Restart(state.WithUnits([sigurd with { Position = TileOf(from) }, foe with { Position = TileOf(target) }]));
                            await keyboard.Choose(from);
                            _map.Camera.CenterOn((target.X + 0.5) * MapFrame.TileSize, (target.Y + 0.5) * MapFrame.TileSize);
                            await keyboard.Choose(isDirect ? target : from);
                            await UntilReady();
                            if (!isDirect)
                            {
                                await keyboard.ChooseOption("Attack");
                                await keyboard.Accept();
                            }

                            await Frames(1);
                            var where = $"{place}, {size}, {from} against {target}, {(isDirect ? "direct" : "from the menu")}";
                            Check(_map.Battle.Step == BattleStep.Forecast && _map.Cursor.Tile == target, $"There is no forecast in {where}");
                            var start = PlacesOfForecast;
                            for (var i = 0; i < 3; i++)
                            {
                                CheckSeen(target, AttackerTile, $"{where}, {WeaponShown}");
                                await keyboard.ChangeWeapon(true);
                                await Frames(1);
                                Check(PlacesOfForecast.SequenceEqual(start), $"The forecast moved in {where}");
                            }
                        }
                    }
                }
            }
        }

        DeleteSettings();
    }

    /// <summary>
    /// If the screen becomes smaller, both are still in it and in sight. A click on another enemy only moves the forecast if it has to.
    /// </summary>
    private async Task CheckForecastAfterChanges()
    {
        // Far from the edges of the map, so that each enemy is on its half of the screen.
        var (from, left, right) = (new Vector2I(35, 14), new Vector2I(34, 14), new Vector2I(36, 14));
        foreach (var place in Enum.GetValues<ForecastPlace>())
        {
            GetWindow().Size = new Vector2I(1680, 720);
            UseForecast(place, showsOutcome: true);
            await OpenGame();
            var mouse = new Mouse(this);
            var state = _map.Battle.State;
            var foes = state.Units.Where(unit => unit.Army == 1).Take(2).ToArray();
            Restart(state.WithUnits(
            [
                state.Unit(0) with { Position = TileOf(from) },
                foes[0] with { Position = TileOf(left) },
                foes[1] with { Position = TileOf(right) },
            ]));
            CenterOn(from);
            await mouse.Choose(from);
            await mouse.Choose(left);
            await Frames(1);
            var start = PlacesOfForecast;
            var middle = GetViewport().GetVisibleRect().GetCenter().X;
            Check(_map.PlaceOf(left).End.X < middle && _map.PlaceOf(right).Position.X > middle);
            foreach (var target in new[] { right, left })
            {
                await mouse.ChangeTarget(true, target);
                await Frames(1);
                Check(_map.Cursor.Tile == target && PlacesOfForecast.SequenceEqual(start), $"The forecast moved with a click on {target}, in {place}");
                CheckSeen(target, AttackerTile, $"{place}, after a click on {target}");
            }

            foreach (var center in new Vector2I[] { new(23, 14), new(45, 14), new(35, 10), new(35, 18) })
            {
                GetWindow().Size = new Vector2I(1680, 720);
                await Frames(3);
                CenterOn(center);
                GetWindow().Size = new Vector2I(640, 360);
                await Frames(3);
                CheckSeen(left, AttackerTile, $"{place}, smaller, from {center}");
            }

            // Closed right after a change of size, and before the windows get to their new places.
            GetViewport().EmitSignal(Viewport.SignalName.SizeChanged);
            GetViewport().PushInput(new InputEventAction { Action = "cancel", Pressed = true });
            Check(_map.Battle.Step != BattleStep.Forecast);
            var tile = _map.Cursor.Tile;
            GetTree().EmitSignal(SceneTree.SignalName.ProcessFrame);
            Check(tile != left && _map.Cursor.Tile == tile, $"The forecast took the cursor from {tile} to {_map.Cursor.Tile} after closing, in {place}");
        }

        DeleteSettings();

        void CenterOn(Vector2I tile) => _map.Camera.CenterOn((tile.X + 0.5) * MapFrame.TileSize, (tile.Y + 0.5) * MapFrame.TileSize);
    }

    /// <summary>
    /// As close as the camera gets, if one weapon attacks from above and another from below, the bar has no place away from both tiles.
    /// Then it moves with the weapon, because seeing the two who fight matters more.
    /// </summary>
    private async Task CheckForecastWithoutRoom()
    {
        GetWindow().Size = new Vector2I(1600, 900);
        UseForecast(ForecastPlace.Bottom, showsOutcome: true);
        await OpenGame();
        var keyboard = new Keyboard(this);
        var (from, target) = (new Vector2I(44, 5), new Vector2I(44, 3));
        var state = _map.Battle.State;
        var foe = state.UnitAt(new Tile(Barbarian.X, Barbarian.Y))!;
        var sigurd = state.Unit(0);
        // The friends leave only the tile above for the sword.
        var friends = state.Units.Where(unit => unit.Army == 0 && unit.Id != 0 && unit.InsideCastle is null).Take(3)
            .Zip([new Tile(44, 4), new Tile(43, 3), new Tile(45, 3)], (unit, tile) => unit with { Position = tile });
        Restart(state.WithUnits(
        [
            sigurd with { Position = TileOf(from), Inventory = [sigurd.Inventory[0], Weapon("Javelin")] },
            foe with { Position = TileOf(target) },
            .. friends,
        ]));
        await keyboard.Choose(from);
        Frame.ZoomBy(Frame.MaxZoom - Frame.Zoom, 0, 0);
        await keyboard.Choose(target);
        var tiles = new HashSet<Vector2I>();
        var places = new HashSet<Vector2>();
        for (var i = 0; i < 4; i++)
        {
            await Frames(1);
            tiles.Add(AttackerTile);
            places.Add(PlacesOfForecast.Single());
            CheckSeen(target, AttackerTile, $"no room, {WeaponShown}");
            await keyboard.ChangeWeapon(true);
        }

        Check(tiles.SetEquals([from, new(44, 2)]) && places.Count == 2, $"It attacks from {string.Join(" ", tiles)}, with the bar at {string.Join(" ", places)}");
        DeleteSettings();
    }

    /// <summary>The same wherever the map lets the camera be, with every zoom and in every size.</summary>
    private async Task CheckForecastPlaces()
    {
        foreach (var size in StyleSizes.Append(new(1600, 900)).Append(new(640, 360)))
        {
            GetWindow().Size = size;
            foreach (var (place, showsOutcome) in new[] { (ForecastPlace.Side, false), (ForecastPlace.Side, true), (ForecastPlace.Bottom, true) })
            {
                UseForecast(place, showsOutcome);
                await OpenGame();
                PlaceEnemies();
                var keyboard = new Keyboard(this);
                await keyboard.Choose(Sigurd);
                await keyboard.Choose(Barbarian);
                await Frames(1);
                var frame = _map.Camera.Frame;
                for (var zoom = frame.MinZoom; zoom <= frame.MaxZoom; zoom++)
                {
                    frame.ZoomBy(zoom - frame.Zoom, 0, 0);
                    foreach (var (x, y) in new[] { (0, 0), (33, 17) })
                    {
                        _map.Camera.CenterOn(x * MapFrame.TileSize, y * MapFrame.TileSize);
                        var (left, top) = frame.NearestVisible(0, 0);
                        var (right, bottom) = frame.NearestVisible(63, 31);
                        string? wrong = null;
                        for (var tile = new Vector2I(left, top); tile.Y <= bottom; tile = tile.X < right ? tile + Vector2I.Right : new(left, tile.Y + 1))
                        {
                            wrong ??= WrongAround(tile);
                        }

                        Check(wrong is null, $"{wrong}, in {place}, {(showsOutcome ? "with the outcome, " : "")}{size}, zoom {zoom}");
                    }
                }
            }
        }

        DeleteSettings();

        string? WrongAround(Vector2I target)
        {
            foreach (var way in Ways)
            {
                var from = target + way;
                if (from.X is < 0 or > 63 || from.Y is < 0 or > 31)
                {
                    continue;
                }

                Forecast.Place = null;
                Forecast.PlaceAway(_map.BodyOf(target), _map.BodyOf(from), []);
                if (WhatForecastHides(target, from) is { } wrong)
                {
                    return $"{wrong}, with {from} against {target}";
                }
            }

            return null;
        }
    }

    // From the four sides, near and from afar.
    private static Vector2I[] Ways =>
        [new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(2, 0), new(-2, 0), new(0, 2), new(0, -2), new(1, 1), new(-1, 1), new(1, -1), new(-1, -1)];

    private Vector2I AttackerTile => _map.Units.GhostTile ?? _map.Units.Of(0).Tile;

    private Rect2[] RectsOfForecast => [.. Forecast.GetChildren().Cast<Control>().Select(window => window.GetRect())];

    private Vector2[] PlacesOfForecast => [.. Forecast.GetChildren().Cast<Control>().Select(window => window.Position)];

    private void UseForecast(ForecastPlace place, bool showsOutcome)
    {
        DeleteSettings();
        var settings = GameSettings.Load();
        (settings.ForecastPlace, settings.ShowsOutcome) = (place, showsOutcome);
        settings.Save();
    }

    private void CheckSeen(Vector2I target, Vector2I attacker, string where)
    {
        var wrong = WhatForecastHides(target, attacker);
        Check(wrong is null, $"{wrong}, in {where}");
        var screen = GetViewport().GetVisibleRect();
        Check(new[] { target, attacker }.All(tile => screen.Encloses(_map.BodyOf(tile))), $"{target} or {attacker} is out of the screen in {where}");
    }

    /// <summary>
    /// Returns null if the windows of the forecast are on the screen, and cover neither the target with its cursor nor the attacker.
    /// </summary>
    /// <param name="places">Where the windows are, or null for where they are now.</param>
    private string? WhatForecastHides(Vector2I target, Vector2I attacker, Rect2[]? places = null)
    {
        var screen = GetViewport().GetVisibleRect();
        var windows = places ?? RectsOfForecast;
        var (one, other) = (_map.PlaceOf(target), _map.PlaceOf(attacker));
        // The corners of the cursor take 3 pixels around the tile, and the head of a rider 4 of the tile above.
        var pixel = one.Size.X / MapFrame.TileSize;
        Rect2[] bodies = [one.Grow(3 * pixel), one.GrowSide(Side.Top, 4 * pixel), other.GrowSide(Side.Top, 4 * pixel)];
        return !windows.All(screen.Encloses) ? $"The forecast at {string.Join(" ", windows)} is out of the screen"
            : windows.Any(window => bodies.Any(body => window.Intersects(body)))
                ? $"The forecast at {string.Join(" ", windows)} covers {string.Join(" ", bodies)}"
            : null;
    }

    private ForecastWindow Forecast => _map.Interface.GetChildren().OfType<ForecastWindow>().Single(window => window.Visible);

    /// <summary>Where each number ends.</summary>
    private static Vector2[] ValuesIn(Control window) =>
    [
        .. LabelsIn(window).Where(label => label.Text.Length > 0 && (char.IsAsciiDigit(label.Text[0]) || label.Text == "--"))
            .Select(label => label.GetGlobalRect()).Select(place => new Vector2(place.End.X, place.GetCenter().Y)),
    ];

    /// <summary>What a weapon gives stays in the same place, whether it is more, less or the same as with the other.</summary>
    private async Task CheckWeaponInPlace()
    {
        await OpenGame();
        var window = new WeaponWindow { CustomMinimumSize = new Vector2(200, 0) };
        _map.Interface.AddChild(window);
        var equipped = new WeaponNumbers(20, 90, 30);
        var places = new List<Vector2[]>();
        foreach (var weapon in new[] { equipped, new WeaponNumbers(25, 80, 30), new WeaponNumbers(8, 100, 31) })
        {
            window.Show(weapon, equipped);
            await Frames(2);
            places.Add(ValuesIn(window));
        }

        Check(places[0].Length == 3 && places.All(place => place.SequenceEqual(places[0])), string.Join(" | ", places.Select(place => string.Join(" ", place))));
        window.Free();
    }

    /// <summary>In every size, the text of a conversation is inside its box, and neither the faces nor the buttons cover it.</summary>
    private async Task CheckDialogueBoxes()
    {
        var backdrops = BackdropData.Load(Path.Combine(DataFolder, "backdrops"));
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await OpenGame();
            foreach (int? backdrop in new int?[] { null, 0 })
            {
                var where = $"{size}, {(backdrop is null ? "over the map" : "in front of a picture")}";
                var script = new DialogueScript([], 1);
                var view = new DialogueView(script, LabelText.FontFor("a"), DataFolder, backdrops, backdrop);
                var buttons = new SkipButtons(() => { }, () => { }, () => { });
                _map.Interface.AddChild(view);
                _map.Interface.AddChild(buttons);
                view.Refresh();
                buttons.Refresh(isTalking: true, hasLog: true);
                await Frames(2);
                var screen = GetViewport().GetVisibleRect();
                foreach (var side in view.GetChildren().OfType<DialogueSide>())
                {
                    var text = side.GetChild<Control>(0).GetGlobalRect();
                    var (paper, face) = (side.GetGlobalTransform() * side.Paperwork, side.GetGlobalTransform() * side.FacePlace);
                    Check(paper.Encloses(text) && screen.Encloses(paper), $"The text is at {text}, and its box at {paper}, in {where}");
                    Check(!face.Intersects(text), $"The face is at {face}, and the text at {text}, in {where}");
                    foreach (var button in buttons.FindChildren("*", "PanelContainer", true, false).Cast<Control>())
                    {
                        Check(!button.GetGlobalRect().Intersects(face), $"\"{LabelsIn(button).Single().Text}\" covers the face in {where}");
                        Check(!button.GetGlobalRect().Intersects(text), $"\"{LabelsIn(button).Single().Text}\" covers the text in {where}");
                        Check(screen.Encloses(button.GetGlobalRect()), $"\"{LabelsIn(button).Single().Text}\" is not on the screen in {where}");
                    }
                }

                view.Free();
                buttons.Free();
            }
        }
    }

    /// <summary>The letters of the windows whose color never changes stand out as much as those of the menus.</summary>
    private async Task CheckLettersOfFight()
    {
        await OpenTitle();
        var style = Screens.Style!;
        using var picture = PictureFile.Load(Path.Combine(DataFolder, "windows", "experience-plain.png"), new Vector2I(80, 56));
        using var pixels = picture.GetImage();
        var parchment = Enumerable.Range(16, 80 - 32).SelectMany(x => Enumerable.Range(16, 56 - 32).Select(y => pixels.GetPixel(x, y))).ToArray();
        var shades = WindowData.Load(Path.Combine(DataFolder, "windows")).Shades.ToDictionary(shade => shade.Name, shade => shade.Levels);
        var themes = new List<(string Name, Theme Theme)>
        {
            ("dialogue", style.ThemeOf(WindowLook.Dialogue, null)),
            ("experience", style.ThemeOf(WindowLook.Experience, null)),
            ("notice", style.ThemeOf(WindowLook.FightNotice, null)),
            ("level", style.ThemeOf(WindowLook.Level, null)),
        };
        themes.AddRange(Enumerable.Range(0, 4).Select(army => ($"fight of {army}", style.FightThemeOf(army))));
        foreach (var side in Enum.GetValues<Allegiance>())
        {
            themes.Add(($"phase of {side}", style.ThemeOf(WindowLook.Phase, side)));
            themes.Add(($"castle of {side}", style.ThemeOf(WindowLook.CastleName, side)));
            themes.Add(($"message of {side}", style.ThemeOf(WindowLook.Menu, side)));
        }

        var before = themes.Select(theme => theme.Theme.GetColor("font_color", nameof(Label))).ToArray();
        foreach (var (name, theme) in themes)
        {
            foreach (var label in new[] { nameof(Label), WindowStyle.Gain })
            {
                CheckLabel(name, theme, label);
            }
        }

        foreach (var label in Enumerable.Range(0, 4).Select(WindowStyle.NameTextOf).Append(WindowStyle.ButtonText).Append(WindowStyle.MainButtonText))
        {
            CheckLabel("menu", style.ThemeOf(WindowLook.Menu, null), label, label);
        }

        style.UseLetters(LetterColor.Black);
        Check(themes.Select(theme => theme.Theme.GetColor("font_color", nameof(Label))).SequenceEqual(before));
        style.UseLetters(LetterColor.White);

        void CheckLabel(string name, Theme theme, string label, string edgeOf = nameof(Label))
        {
            var letters = theme.GetColor("font_color", label);
            if (theme.GetConstant("outline_size", edgeOf) > 0)
            {
                var edge = Contrast(letters, theme.GetColor("font_outline_color", edgeOf));
                Check(edge >= 4.5f, $"The contrast of {label} is {edge:F2} in {name}");
                return;
            }

            // In the middle line, where the text is. The shade makes some specks of the parchment darker than that, but not most of it.
            var level = name switch { "experience" => shades["experience"][12], "notice" => shades["fight-notice"][16], "level" => 0, _ => throw new InvalidOperationException(name) };
            var less = (float)level / WindowShade.Darkest;
            var contrasts = parchment.Select(color => Contrast(letters, new Color(color.R - less, color.G - less, color.B - less))).Order().ToArray();
            var usual = level == 0 ? contrasts[0] : contrasts[contrasts.Length / 2];
            // The WCAG asks for less of a text as large as that of a notice. The gains are only in the window of the new level.
            Check(usual >= (name == "notice" ? 3 : 4.5f) || (label == WindowStyle.Gain && name != "level"), $"The contrast of {label} is {usual:F2} in {name}");
        }
    }

    /// <summary>A click hurries the phase wherever it is, also on its band.</summary>
    private async Task CheckClickOnPhase()
    {
        GetWindow().Size = new Vector2I(1280, 720);
        var scale = Engine.TimeScale;
        foreach (var (place, isOnBand) in new (Vector2, bool)[] { (new(640, 360), true), (new(200, 400), true), (new(640, 600), false) })
        {
            await OpenGame();
            var keyboard = new Keyboard(this);
            await keyboard.OpenMapMenu();
            Engine.TimeScale = 1;
            await keyboard.ChooseOption("End turn");
            for (var i = 0; !Bands().Any() && i < 300; i++)
            {
                await Frames(1);
            }

            await Frames(3);
            var bands = Bands().ToArray();
            Check(bands.Length == 1 && bands[0].GetGlobalRect().HasPoint(place) == isOnBand);
            await new Mouse(this).Click(place, MouseButton.Left);
            await Frames(3);
            Check(!Bands().Contains(bands[0]), $"A click on {place} does not hurry the phase");
            Engine.TimeScale = scale;
        }

        IEnumerable<PhaseWindow> Bands() =>
            _map.Interface.GetChildren().OfType<PhaseWindow>().Where(window => !window.IsQueuedForDeletion());
    }

    /// <summary>Wherever two fight, neither of their windows covers them or the other window.</summary>
    private async Task CheckHpWindowsInPlace()
    {
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await OpenGame();
            var state = _map.Battle.State;
            var foe = state.UnitAt(new Tile(Barbarian.X, Barbarian.Y))!;
            foreach (var y in new[] { 1, 2, 3, 15, 28, 29, 30 })
            {
                foreach (var x in new[] { 1, 2, 31, 61, 62 })
                {
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1) })
                    {
                        if (y + dy is < 1 or > 30 || x + dx is < 1 or > 62)
                        {
                            continue;
                        }

                        var both = new[] { state.Unit(0) with { Position = new Tile(x, y) }, foe with { Position = new Tile(x + dx, y + dy) } };
                        var alone = state.WithUnits(both);
                        Restart(alone);
                        var show = _map.Battle.Playback.Show([new FightStarted(new BattleForecast(1, FighterOf(0), FighterOf(foe.Id)))], alone, alone);
                        var windows = _map.Interface.GetChildren().OfType<HpWindow>().Where(window => !window.IsQueuedForDeletion()).Select(window => window.GetRect()).ToArray();
                        var bodies = both.Select(unit => _map.PlaceOf(VectorOf(unit.Position))).Select(tile => tile.GrowSide(Side.Top, tile.Size.Y)).ToArray();
                        var where = $"({x}, {y}) against ({x + dx}, {y + dy}) in {size}";
                        Check(windows.Length == 2 && !windows[0].Intersects(windows[1]), $"The windows are at {string.Join(" ", windows)}, {where}");
                        Check(!windows.Any(window => bodies.Any(body => window.Intersects(body))), $"{string.Join(" ", windows)} cover {string.Join(" ", bodies)}, {where}");
                        _map.Battle.Playback.Hurry();
                        await show;
                        await Frames(1);
                    }
                }
            }
        }

        static FighterForecast FighterOf(int id) => new(id, 0, null, 0, 0, 0, 0, 0, 0, 0, 0, 0, false);
    }

    /// <summary>A window with the original's height goes on having it when the pixels become smaller.</summary>
    private async Task CheckLowerWindows()
    {
        GetWindow().Size = new Vector2I(844, 390);
        await OpenGame();
        GameWindow[] windows =
            [new HpWindow("Sigurd", 35, 35, 0), new ExperienceWindow("Sigurd", 30, 10), new MessageWindow("Steel sword broke", WindowLook.FightNotice), new PhaseWindow("Enemy phase", null, 1, Allegiance.Enemy)];
        foreach (var window in windows)
        {
            _map.Interface.AddChild(window);
            // As in the game. It leaves them with the size that they have now.
            if (window is HpWindow or ExperienceWindow)
            {
                window.PlaceAt(new Vector2(100, 100));
            }
        }

        await Frames(2);
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await Frames(3);
            foreach (var window in windows)
            {
                var height = ((FrameBox)window.GetThemeStylebox("panel")).Height!.Value * PixelGrid.UnitOf(window);
                Check(Math.Abs(window.Size.Y - height) < 1, $"{window.GetType().Name} is {window.Size.Y} high, not {height}, in {size}");
            }
        }

        foreach (var window in windows)
        {
            window.Free();
        }
    }

    /// <summary>
    /// A strike takes a point of HP in each frame, from two frames after its sound, with the gauge in other colors until the frame
    /// that follows the last one. As measured in the original.
    /// </summary>
    private async Task CheckDrainingHp()
    {
        await OpenGame();
        var scale = Engine.TimeScale;
        Engine.TimeScale = 1;
        var playback = _map.Battle.Playback;
        var before = _map.Battle.State;
        // More than the time that a strike is shown takes in points.
        var foe = before.UnitAt(new Tile(51, 14))! with { Hp = 60, PersonalStats = new Stats(60, 5, 0, 5, 5, 5, 5, 0) };
        Check(UnitStats.MaxHp(foe) == 60);
        var state = before.With(foe).With(before.Unit(1) with { Hp = 20 });
        var fighter = new FighterForecast(1, 0, null, 0, 0, 0, 0, 0, 0, 0, 0, 0, false);
        var start = new FightStarted(new BattleForecast(1, fighter, fighter with { UnitId = foe.Id }));
        // What each window showed in each frame, by who it is of, and when each sound began.
        List<(ulong Frame, Dictionary<bool, (string Text, int Value, bool IsFalling)> Shown)> seen = [];
        List<(ulong Frame, string Name)> heard = [];
        // After how much is lost Watch hurries, once the gauge has its usual colors, and when it did.
        int? hurriesAt = null;
        var hurried = 0ul;
        Screens.Sound.Began += Hear;
        GetTree().ProcessFrame += Watch;

        foreach (var (result, lost) in new[] { (StrikeResult.Hit, 1), (StrikeResult.Hit, 12), (StrikeResult.Critical, 30), (StrikeResult.Hit, 45), (StrikeResult.Critical, 60) })
        {
            await Show(new Struck(1, foe.Id, result, lost));
            CheckDrain(isOfFoe: true, 60, lost, heard[^1].Frame, $"{result} of {lost}");
            Check(ShownOf(false).All(shown => shown.Value == 20 && !shown.IsFalling));
        }

        // Nothing is lost, and nothing changes its colors.
        foreach (var result in new[] { StrikeResult.Hit, StrikeResult.Missed, StrikeResult.Blocked })
        {
            await Show(new Struck(1, foe.Id, result, 0));
            Check(ShownOf(true).All(shown => shown.Value == 60 && !shown.IsFalling), $"{result} without damage");
        }

        // What a strike gives back goes up as before, with the usual colors.
        await Show(new Struck(1, foe.Id, StrikeResult.Hit, 8), new UnitHealed(1, 20, 28, HealingSource.Strike, 0));
        CheckDrain(true, 60, 8, heard[0].Frame, "strike that heals");
        Check(ShownOf(false).Select(shown => shown.Value).Distinct().SequenceEqual(Enumerable.Range(20, 9)) && ShownOf(false).All(shown => !shown.IsFalling));

        // Hurried at once, halfway and at the end. Nothing is left halfway.
        foreach (var from in new[] { 60, 45, 31 })
        {
            var show = Show(new Struck(1, foe.Id, StrikeResult.Hit, 30), new Struck(foe.Id, 1, StrikeResult.Hit, 5));
            while (heard.Count == 0 || ShownOf(true)[^1].Value != from)
            {
                await Frames(1);
            }

            playback.Hurry();
            await Frames(2);
            Check(ShownOf(true)[^1] == ("30/60", 30, false), $"hurried at {from}: {ShownOf(true)[^1]}");
            await show;
            CheckDrain(false, 20, 5, heard[^1].Frame, $"after hurrying at {from}");
        }

        // Hurried once the gauge has its usual colors again, the next one comes at once.
        foreach (var lost in new[] { 1, 12, 29, 0 })
        {
            // From the signal, before the game goes on to the next frame.
            hurriesAt = lost;
            await Show(new Struck(1, foe.Id, StrikeResult.Hit, lost), new Struck(foe.Id, 1, StrikeResult.Hit, 5));
            Check(hurriesAt is null && heard[^1].Frame - hurried <= 2, $"hurried after losing {lost}, the next strike comes {heard[^1].Frame - hurried} frames later");
        }

        // What the last strike leaves is seen, although its window closes next.
        foreach (var from in new[] { 60, 45, 31 })
        {
            var show = Show(new Struck(1, foe.Id, StrikeResult.Hit, 30), new ExperienceGained(1, 10));
            while (heard.Count == 0 || ShownOf(true)[^1].Value != from)
            {
                await Frames(1);
            }

            playback.Hurry();
            while (!show.IsCompleted)
            {
                await Frames(1);
            }

            await show;
            var left = ShownOf(true).Count(shown => shown == ("30/60", 30, false));
            Check(left is >= 5 and <= 8, $"the last strike, hurried at {from}, shows what is left in {left} frames");
        }

        // One strike after another, on both sides. The one that falls loses its window only after it is empty, and leaves the map.
        seen.Clear();
        heard.Clear();
        await playback.Show(
            [start, new Struck(1, foe.Id, StrikeResult.Hit, 10), new Struck(foe.Id, 1, StrikeResult.Hit, 5), new Struck(1, foe.Id, StrikeResult.Hit, 50), new UnitDefeated(foe.Id, 1, Defeat.Died)],
            state,
            state.WithUnits(state.Units.Where(unit => unit.Id != foe.Id)));
        await Frames(2);
        Check(!_map.Units.Has(foe.Id) && seen[^1].Shown.Count == 0);
        var strikes = heard.Where(sound => sound.Name is "hit" or "fatal").Select(sound => sound.Frame).ToArray();
        Check(strikes.Length == 3);
        CheckDrain(true, 60, 10, strikes[0], "first strike", strikes[2]);
        CheckDrain(false, 20, 5, strikes[1], "answer");
        CheckDrain(true, 50, 50, strikes[2], "last strike");
        Check(heard.Single(sound => sound.Name.StartsWith("cry")).Frame > strikes[2] + 52);

        GetTree().ProcessFrame -= Watch;
        Screens.Sound.Began -= Hear;
        Engine.TimeScale = scale;

        async Task Show(params BattleEvent[] events)
        {
            seen.Clear();
            heard.Clear();
            await playback.Show([start, .. events], state, state);
        }

        (string Text, int Value, bool IsFalling)[] ShownOf(bool isOfFoe) => [.. seen.Where(frame => frame.Shown.ContainsKey(isOfFoe)).Select(frame => frame.Shown[isOfFoe])];

        void CheckDrain(bool isOfFoe, int hp, int lost, ulong sound, string what, ulong until = ulong.MaxValue)
        {
            var maxHp = UnitStats.MaxHp(isOfFoe ? foe : state.Unit(1));
            var frames = seen.Where(frame => frame.Frame >= sound && frame.Frame < until && frame.Shown.ContainsKey(isOfFoe)).ToArray();
            var falling = frames.Where(frame => frame.Shown[isOfFoe].IsFalling).ToArray();
            Check(falling.Select(frame => frame.Shown[isOfFoe].Value).SequenceEqual(Enumerable.Range(1, lost).Select(point => hp - point)), $"{what}: {string.Join(" ", falling.Select(frame => frame.Shown[isOfFoe].Value))}");
            // What comes in a frame may be seen in the next one.
            Check(falling.Length > 0 && falling[0].Frame - sound is 2 or 3, $"{what}: begins {falling.FirstOrDefault().Frame - sound} frames later");
            Check(falling.Length > 0 && falling[^1].Frame - falling[0].Frame == (ulong)lost - 1, $"{what}: not a point in each frame");
            Check(frames.All(frame => frame.Shown[isOfFoe].Text == $"{frame.Shown[isOfFoe].Value}/{maxHp}"), $"{what}: the number is not the one of the gauge");
            Check(frames.Length > 0 && frames[^1].Shown[isOfFoe] == ($"{hp - lost}/{maxHp}", hp - lost, false), $"{what}: ends in {frames.LastOrDefault().Shown?[isOfFoe]}");
        }

        void Hear(string name) => heard.Add((Engine.GetProcessFrames(), name));

        void Watch()
        {
            var windows = _map.Interface.GetChildren().OfType<HpWindow>().Where(window => !window.IsQueuedForDeletion());
            var shown = new Dictionary<bool, (string, int, bool)>();
            foreach (var window in windows)
            {
                var labels = LabelsIn(window).Select(label => label.Text).ToArray();
                var gauge = window.FindChildren("*", nameof(Control), owned: false).OfType<Gauge>().Single();
                shown[labels[0] == Names.Of(foe)] = (labels[^1], gauge.Value, gauge.IsFalling);
            }

            seen.Add((Engine.GetProcessFrames(), shown));
            if (hurriesAt is { } lost && heard.Count > 0 && shown[true] == ($"{60 - lost}/60", 60 - lost, false))
            {
                hurriesAt = null;
                hurried = Engine.GetProcessFrames();
                playback.Hurry();
            }
        }
    }

    /// <summary>A gauge is only empty with nothing, and only full with all.</summary>
    private void CheckGauge()
    {
        foreach (var (max, length) in new[] { (80, 60), (20, 60), (100, 100), (35, 64) })
        {
            var filled = Enumerable.Range(0, max + 1).Select(value => Gauge.FilledOf(value, max, length)).ToArray();
            Check(filled[0] == 0 && filled[1] > 0 && filled[^2] < length && filled[^1] == length);
            Check(filled.Zip(filled.Skip(1)).All(pair => pair.First <= pair.Second));
        }
    }

    private static float Contrast(Color one, Color other) =>
        Math.Max(LightOf(one), LightOf(other)) / Math.Min(LightOf(one), LightOf(other));
}
