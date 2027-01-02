using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Extractor;
using Fe4.Game.Map;
using Fe4.Game.Menus;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>The windows with the look of the original.</summary>
public partial class InputCheck
{
    // 16:9, 21:9, a phone's, one with less room at the sides, and some that Godot must scale by a fraction.
    private Vector2I[] StyleSizes =>
    [
        new(1280, 720), new(1680, 720), new(844, 390), new(1024, 768), new(1366, 768), new(1511, 647), new(2400, 1080),
        // Where the letters of the original are the largest for the window.
        .. _font == TextFont.Original ? new Vector2I[] { new(1120, 630), new(1470, 630) } : [],
    ];

    /// <summary>Each pixel of the pictures takes a whole number of the screen's, and starts on one, wherever the window is.</summary>
    private async Task CheckPixels()
    {
        await OpenGame();
        await new Keyboard(this).OpenMapMenu();
        var menu = OpenedMenu;
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await Frames(3);
            Check(await DrawnAfter(menu, () => { }) == 0, "Nothing has changed");
            foreach (var place in new Vector2[] { new(100, 100), new(33.3f, 71.7f) })
            {
                menu.Position = place;
                var grid = PixelGrid.Of(menu, new Rect2(Vector2.Zero, menu.Size));
                var toScreen = GetViewport().GetFinalTransform() * menu.GetGlobalTransformWithCanvas();
                var pixels = toScreen * grid.ToItem;
                Check(
                    pixels.X.IsEqualApprox(new Vector2(grid.Scale, 0)) && pixels.Y.IsEqualApprox(new Vector2(0, grid.Scale)),
                    $"A pixel takes {pixels.X} and {pixels.Y} in {size}");
                Check((pixels.Origin - pixels.Origin.Round()).Length() < 0.01f, $"The window starts at {pixels.Origin} in {size}");
                // As alike as a whole number lets it, and never less than one.
                Check(Math.Abs(grid.Scale - PixelGrid.PixelSize * toScreen.Scale.X) <= 0.5f && grid.Scale >= 1);
                Check(((grid.Size * grid.Scale) - toScreen.Scale * menu.Size).Abs() is { X: <= 1, Y: <= 1 });
            }

            // In the place where the original's pixels were, they would not be on the screen's any more.
            Check(await DrawnAfter(menu, () => menu.Position += new Vector2(0.4f, 0)) > 0);
        }

        // Counts how many times it is drawn again.
        async Task<int> DrawnAfter(CanvasItem item, Action change)
        {
            var times = 0;
            void Count() => times++;
            item.Draw += Count;
            change();
            await Frames(3);
            item.Draw -= Count;
            return times;
        }
    }

    /// <summary>In every size, and with the names in both languages, the windows fit in the screen and the texts in the windows.</summary>
    private async Task CheckStyledWindows()
    {
        foreach (var isJapanese in new[] { false, true })
        {
            foreach (var size in StyleSizes)
            {
                GetWindow().Size = size;
                DeleteSettings();
                await OpenGame();
                var state = isJapanese ? InJapanese(_map.Battle.State) : _map.Battle.State;
                Restart(state);
                await CheckStyledMap(state, $"{size}, {(isJapanese ? "Japanese" : "English")}");
            }
        }

        // The title has the same menus.
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await OpenTitle();
            await Frames(2);
            CheckStyled(Screens.Title!.Menu, $"title, {size}");
            await new Keyboard(this).ChooseInTitle("Options");
            await Frames(2);
            CheckStyled(Screens.Title!.Menu, $"options in the title, {size}");
        }
    }

    private async Task CheckStyledMap(BattleState state, string where)
    {
        var keyboard = new Keyboard(this);
        _map.Cursor.PlaceAt(Sigurd);
        await Frames(3);
        CheckStyled(_map.Panel, $"unit, {where}");
        Check(_map.Panel.Theme == ThemeOf(Allegiance.Own));
        _map.Cursor.PlaceAt(Barbarian);
        await Frames(3);
        CheckStyled(_map.Panel, $"enemy, {where}");
        Check(_map.Panel.Theme == ThemeOf(Allegiance.Enemy));

        await keyboard.Choose(Sigurd);
        await keyboard.Choose(Sigurd);
        await UntilReady();
        CheckAllStyled($"menu of the unit, {where}", 1);
        // With what each weapon gives.
        await keyboard.ChooseOption("Equip");
        CheckAllStyled($"weapons, {where}", 2);
        await keyboard.Back();
        await keyboard.Back();
        await keyboard.Back();

        await keyboard.OpenMapMenu();
        CheckAllStyled($"menu of the map, {where}", 1);
        await keyboard.ChooseOption("Options");
        CheckAllStyled($"options, {where}", 1);
        await keyboard.ChooseOption("Castle");
        await keyboard.Back();
        await keyboard.Back();

        // More than the list shows at once.
        var alec = state.Unit(2);
        Restart(state.WithUnits(
        [
            .. state.Units,
            .. Enumerable.Range(0, 20).Select(i => Home(alec) with
            {
                Id = 1000 + i,
                Character = alec.Character with { Id = 1000 + i, GenerationId = i + 1 },
                HasActed = i % 2 == 1,
            }),
        ]));
        await keyboard.Choose(HomeGate);
        CheckAllStyled($"castle, {where}", 1);
        await keyboard.Accept();
        CheckAllStyled($"commands in the castle, {where}", 2);

        // From the last one and back, the list still shows which it is.
        await keyboard.Back();
        do
        {
            await Tap(PhysicalKey(Key.Up));
        }
        while (OpenedMenu.Selected < 10);

        await Frames(3);
        CheckMarkedRow($"the end of the list, {where}");
        await keyboard.Accept();
        await keyboard.Back();
        await Frames(3);
        CheckMarkedRow($"back in the list, {where}");
        await keyboard.Back();

        Theme ThemeOf(Allegiance side) => Screens.Style!.ThemeOf(WindowLook.Unit, side);
    }

    private void CheckMarkedRow(string where)
    {
        var list = OpenedMenu.FindChildren("*", "ScrollContainer", true, false).Cast<ScrollContainer>().Single();
        var row = list.GetChild(0).GetChild<Control>(OpenedMenu.Selected).GetGlobalRect();
        Check(OpenedMenu.Selected == list.GetChild(0).GetChildCount() - 1, $"The row {OpenedMenu.Selected} is not the last one in {where}");
        Check(list.GetGlobalRect().Grow(0.5f).Encloses(row), $"The marked row is at {row}, out of {list.GetGlobalRect()}, in {where}");
    }

    /// <summary>With any window open, the screen can change its shape.</summary>
    private async Task CheckWindowsInAnotherSize()
    {
        var keyboard = new Keyboard(this);
        foreach (var (name, count, open) in new (string, int, Func<Task>)[]
            {
                ("the menu of the map", 1, keyboard.OpenMapMenu),
                ("the weapons", 2, async () =>
                {
                    await keyboard.Choose(Sigurd);
                    await keyboard.Choose(Sigurd);
                    await UntilReady();
                    await keyboard.ChooseOption("Equip");
                }),
                ("the castle", 2, async () =>
                {
                    await keyboard.OpenMapMenu();
                    await keyboard.ChooseOption("Options");
                    await keyboard.ChooseOption("Castle");
                    await keyboard.Back();
                    await keyboard.Back();
                    await keyboard.Choose(HomeGate);
                    await keyboard.Accept();
                }),
            })
        {
            GetWindow().Size = new Vector2I(1680, 720);
            DeleteSettings();
            await OpenGame();
            Restart(_map.Battle.State.With(Home(_map.Battle.State.Unit(1))));
            await open();
            CheckAllStyled($"{name}, at first", count);
            foreach (var size in StyleSizes)
            {
                // As when the player drags its edge.
                GetWindow().Size = size + new Vector2I(40, 0);
                GetWindow().Size = size + new Vector2I(20, 0);
                GetWindow().Size = size;
                await Frames(4);
                CheckAllStyled($"{name}, now in {size}", count);
            }
        }
    }

    private void CheckAllStyled(string where, int count)
    {
        var windows = _map.Interface.GetChildren().OfType<GameWindow>().Where(window => window.Visible && window != _map.Panel && window != _map.Terrain).ToArray();
        Check(windows.Length == count, $"{windows.Length} windows in the {where}");
        foreach (var window in windows)
        {
            CheckStyled(window, where);
        }
    }

    private void CheckStyled(GameWindow window, string where)
    {
        var place = window.GetGlobalRect();
        Check(ScreenNow.Encloses(place), $"The window takes {place} in {where}");
        var frame = window.GetThemeStylebox("panel");
        Check(frame is FrameBox, $"No look in {where}");
        var inside = place.GrowIndividual(
            -frame.GetMargin(Side.Left), -frame.GetMargin(Side.Top), -frame.GetMargin(Side.Right), -frame.GetMargin(Side.Bottom)).Grow(0.5f);
        // The dialogs are windows of their own.
        foreach (var label in LabelsIn(window).Where(label => label.GetWindow() == window.GetWindow()))
        {
            var text = label.GetGlobalRect();
            // Those of a list may be further down, but not to a side.
            var isInList = window.FindChildren("*", "ScrollContainer", true, false).Any(list => list.IsAncestorOf(label));
            Check(
                text.Position.X >= inside.Position.X && text.End.X <= inside.End.X
                    && (isInList || (text.Position.Y >= inside.Position.Y && text.End.Y <= inside.End.Y)),
                $"\"{label.Text}\" takes {text}, out of {inside}, in {where}");
            Check(
                label.Size.X >= label.GetMinimumSize().X && label.Size.Y >= label.GetMinimumSize().Y && !label.ClipText,
                $"\"{label.Text}\" is cut in {where}");
        }
    }

    /// <summary>With either color, the letters stand out from what they are on: their edge, or the background if they have none.</summary>
    private async Task CheckLetters()
    {
        DeleteSettings();
        await OpenTitle();
        var menu = Screens.Title!.Menu;
        using var picture = PictureFile.Load(Path.Combine(DataFolder, "windows", "menu-plain.png"), new Vector2I(88, 56));
        using var pixels = picture.GetImage();
        // All the tones of the pattern, inside the border.
        var backgrounds = Enumerable.Range(16, 88 - 32).SelectMany(x => Enumerable.Range(16, 56 - 32).Select(y => pixels.GetPixel(x, y))).Distinct().ToArray();
        Check(backgrounds.Length > 1);
        foreach (var letters in Enum.GetValues<LetterColor>())
        {
            Screens.Style!.UseLetters(letters);
            CheckContrast(menu.Theme, backgrounds, letters.ToString());
            CheckContrast(SetupStyle.Create(letters), [SetupStyle.Paper, SetupStyle.Grain], $"{letters}, when it asks for the ROMs");
        }

        // The windows with the color of a side do not change.
        var unit = Screens.Style!.ThemeOf(WindowLook.Unit, Allegiance.Enemy);
        var before = unit.GetColor("font_color", nameof(Label));
        Screens.Style.UseLetters(LetterColor.White);
        Check(unit.GetColor("font_color", nameof(Label)) == before);
    }

    private void CheckContrast(Theme theme, Color[] behind, string where)
    {
        var hasEdge = theme.GetConstant("outline_size", nameof(Label)) > 0;
        foreach (var background in behind)
        {
            var around = hasEdge ? theme.GetColor("font_outline_color", nameof(Label)) : background;
            foreach (var style in new[] { nameof(Label), WindowStyle.Dim, WindowStyle.Problem })
            {
                var color = theme.GetColor("font_color", style);
                // What the WCAG asks for a normal text.
                Check(Contrast(color, around) >= 4.5f, $"The contrast of {style} is {Contrast(color, around):F2} in {where}");
                var dimmed = Contrast(background.Lerp(color, WindowStyle.DimmedRow), background.Lerp(around, WindowStyle.DimmedRow));
                Check(dimmed >= 3, $"The contrast of {style} is {dimmed:F2} in a dimmed row, in {where}");
            }
        }
    }

    /// <summary>With what Godot's own controls look at, unlike the actions of the game.</summary>
    private static InputEventKey Pressing(Key key) => new() { Keycode = key, PhysicalKeycode = key };

    private static float LightOf(Color color) => color.SrgbToLinear().Luminance + 0.05f;

    /// <summary>On a phone the same window has no place to write, and says at once that a file is not the ROM.</summary>
    private async Task CheckPhoneRomScreen()
    {
        var folder = System.IO.Directory.CreateTempSubdirectory("fe4-phone-");
        var setup = new RomSetup(onPhone: true);
        try
        {
            AddChild(setup);
            var installed = false;
            setup.Configure(new DataInstallation(folder.FullName), "", _ => installed = true);
            await Frames(3);
            CheckStyled(setup, "what asks for the ROMs on a phone");
            var fields = setup.FindChildren("*", nameof(LineEdit), true, false).Cast<LineEdit>().ToList();
            var start = setup.FindChildren("*", nameof(Button), true, false).Cast<Button>().Single(button => button.Text == "Extract data");
            Check(fields.Count == 2 && fields.All(field => !field.Editable && field.Text == "Not chosen"));
            start.EmitSignal(BaseButton.SignalName.Pressed);
            Check(Says("Choose the Japanese 1.0 ROM to continue."));

            var file = System.IO.Path.Combine(folder.FullName, "content");
            await System.IO.File.WriteAllBytesAsync(file, new byte[0x8000]);
            setup.Choose(optional: false, file);
            Check(Says("This file is not the Japanese 1.0 ROM. Expected SHA-1 " + SupportedRoms.JapaneseSha1));
            setup.Choose(optional: true, file);
            Check(Says("This file is not the supported Project Naga ROM. Expected SHA-1 " + SupportedRoms.ProjectNagaSha1));
            await System.IO.File.WriteAllBytesAsync(file, [.. "PATCH"u8, 0, 0, 0, 0, 1, 42, .. "EOF"u8]);
            setup.Choose(optional: true, file);
            Check(fields[1].Text == "Ready" && fields[0].Text == "Not chosen");
            await System.IO.File.WriteAllBytesAsync(file, "PATCH"u8.ToArray());
            setup.Choose(optional: true, file);
            Check(Says("Invalid or damaged IPS patch.") && fields[1].Text == "Not chosen");
            await System.IO.File.WriteAllBytesAsync(file, "PK\x03\x04, and nothing else"u8.ToArray());
            setup.Choose(optional: false, file);
            Check(Says("The ZIP could not be opened. It is damaged, or it has a password"));
            await System.IO.File.WriteAllBytesAsync(file, []);
            setup.Choose(optional: false, file);
            Check(Says("The file could not be read whole."));
            await System.IO.File.WriteAllBytesAsync(file, new byte[Rom.MaxFileSize + 1]);
            setup.Choose(optional: false, file);
            Check(Says("This file is too large to be a SNES ROM."));
            setup.Choose(optional: false, file + "-missing");
            Check(Says("The file could not be read (FileNotFound)."));
            Check(!start.Disabled && !installed && fields.All(field => field.Text == "Not chosen"));
        }
        finally
        {
            setup.Free();
            folder.Delete(recursive: true);
        }

        bool Says(string text) => LabelsIn(setup).Any(label => label.Text.StartsWith(text));
    }

    /// <summary>The window that asks for the ROMs is in the middle of the screen, and says all that it has to.</summary>
    private async Task CheckRomScreen()
    {
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await OpenTitle();
            var main = GetChildren().OfType<Main>().Single();
            Screens.Free();
            main.Setup("Expected Japanese 1.0 and optional Project Naga. Check files and write access, then retry.\nIt could not be read.");
            await Frames(3);
            var setup = main.FindChildren("*", "PanelContainer", true, false).OfType<RomSetup>().Single();
            var dialogs = setup.FindChildren("*", nameof(FileDialog), true, false).Cast<FileDialog>().ToList();
            Check(dialogs.Count == 2 && !dialogs[0].Filters.Single().Contains("*.ips") && dialogs[1].Filters.Single().Contains("*.ips"));
            var screen = ScreenNow;
            Check((setup.GetGlobalRect().GetCenter() - screen.GetCenter()).Length() <= 1, $"It is at {setup.GetGlobalRect()} in {screen}");
            Check(main.GetChildren().OfType<PixelPanel>().Single().GetGlobalRect() == screen);
            CheckStyled(setup, $"what asks for the ROMs, {size}");

            // Longer than the screen.
            var message = LabelsIn(setup).Single(label => label.Text.EndsWith("It could not be read."));
            message.SetGameText($"Could not find a part of the path '/{string.Concat(Enumerable.Repeat("a-folder/", 200))}game.zip'.");
            await Frames(3);
            Check(screen.Encloses(setup.GetGlobalRect()) && (setup.GetGlobalRect().GetCenter() - screen.GetCenter()).Length() <= 1,
                $"With a long message it is at {setup.GetGlobalRect()} in {screen}");
            var scroll = (ScrollContainer)message.GetParent();
            Check(message.Size.Y > scroll.Size.Y);
            // From the button above, with the keys and with the D-pad, and back.
            setup.FindChildren("*", "Button", true, false).Cast<Button>().Single(button => button.Text == "Extract data").GrabFocus();
            await Tap(Pressing(Key.Down));
            Check(scroll.HasFocus() && scroll.ScrollVertical == 0 && IsMarked());
            await Tap(Pressing(Key.Down));
            var line = scroll.ScrollVertical;
            Check(line > 0);
            await Tap(new InputEventJoypadButton { ButtonIndex = JoyButton.DpadDown });
            Check(scroll.ScrollVertical == 2 * line);
            await Tap(Pressing(Key.Pagedown));
            Check(scroll.ScrollVertical > 3 * line);
            await Tap(Pressing(Key.End));
            Check(
                scroll.HasFocus() && Math.Abs(message.GetGlobalRect().End.Y - scroll.GetGlobalRect().End.Y) <= 1,
                $"The message ends at {message.GetGlobalRect().End.Y}, and its place at {scroll.GetGlobalRect().End.Y}");
            await Tap(Pressing(Key.Home));
            await Tap(Pressing(Key.Up));
            Check(scroll.ScrollVertical == 0 && !scroll.HasFocus() && !IsMarked());

            bool IsMarked() => ((Control)scroll.GetParent()).GetThemeStylebox("panel") is StyleBoxFlat { BorderWidthTop: > 0 };
        }
    }

    /// <summary>As the extractor leaves the names with only the Japanese ROM.</summary>
    private static BattleState InJapanese(BattleState state) => state.WithUnits(
    [
        .. state.Units.Select(unit => unit with
        {
            Character = unit.Character with { EnglishName = null },
            Class = unit.Class with { EnglishName = null },
            Inventory = [.. unit.Inventory.Select(item => item with { Item = item.Item with { EnglishName = null } })],
        }),
    ]);
}
