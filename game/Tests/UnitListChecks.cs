using Fe4.Core.Battle;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

public partial class InputCheck
{
    private UnitListScreen Roster => _map.Interface.GetChildren().OfType<UnitListScreen>().Single(screen => screen.Visible);

    private async Task CheckUnitListPart()
    {
        foreach (var device in Devices)
        {
            await Run(() => CheckUnitList(device));
        }

        await Run(CheckLongList);
        await Run(CheckListFits);
        await WithControls(CheckListFits);
    }

    private Task CheckUnitListLettersPart() => WithOriginalLetters(CheckListFits, () => WithControls(CheckListFits));

    // A column name can also be at the top, above its heading, if the player has sorted by it.
    private Vector2 InList(string text) => LabelsIn(Roster).Last(label => label.Text == text).GetGlobalRect().GetCenter();

    private async Task CheckUnitList(Device device)
    {
        await OpenGame();
        var battle = _map.Battle;
        var state = battle.State;
        var luck = battle.Save();
        await device.OpenMapMenu();
        var before = _map.Cursor.Tile;
        Check(OpenedMenu.SelectedText == "Units");
        await device.ChooseOption("Units");
        Check(battle.Step == BattleStep.Units && Roster.PageNow == 0 && Roster.Row == 0);
        if (device is Mouse mouse)
        {
            await mouse.Click(InList(">"), MouseButton.Left);
            await mouse.Click(InList("Gold"), MouseButton.Left);
            Check(InList("Sigurd").Y < InList("Noish").Y);
            await mouse.Click(InList("Gold"), MouseButton.Left);
            Check(InList("Sigurd").Y > InList("Noish").Y);
            await mouse.Click(InList("Alec"), MouseButton.Right);
        }
        else
        {
            var buttons = (Buttons)device;
            await buttons.ChangeWeapon(true);
            await buttons.ChangeTarget(false, default);
            for (var i = 0; i < 9; i++)
            {
                await buttons.ChangeWeapon(true);
            }

            Check(Roster.Column == 9);
            await buttons.Accept();
            Check(InList("Sigurd").Y < InList("Noish").Y);
            await SheetButton();
            Check(InList("Sigurd").Y > InList("Noish").Y);
            await device.Back();
            await buttons.ChangeTarget(true, default);
            await SheetButton();
        }

        Check(battle.Step == BattleStep.Sheet && Sheet.UnitId == 2);
        await device.NextUnit();
        await device.CloseSheet();
        Check(Roster.Row == 1 && Roster.PageNow == 1 && Roster.Column is null);
        if (device is Mouse pointer)
        {
            await pointer.Click(InList("Back"), MouseButton.Left);
        }
        else
        {
            await device.Back();
        }

        Check(battle.Step == BattleStep.Free && _map.Cursor.Tile == before && battle.State == state);
        Check(battle.Save().LuckPosition == luck.LuckPosition && battle.Save().LuckTable.SequenceEqual(luck.LuckTable));
        await device.OpenMapMenu();
        await device.ChooseOption("Units");
        Check(Roster.PageNow == 1 && InList("Sigurd").Y > InList("Noish").Y);
        await ChooseFirst();
        Check(battle.Step == BattleStep.Free && _map.Cursor.Tile == _map.Units.Of(1).Tile);
        Restart(state.With(Home(state.Unit(1)) with { HasActed = true }));
        await device.OpenMapMenu();
        await device.ChooseOption("Units");
        await ChooseFirst();
        Check(battle.Step == BattleStep.Castle && Castle.Seat == 5 && _map.Cursor.Tile == HomeGate);

        Task SheetButton() => Tap(device is Keyboard ? PhysicalKey(Key.R) : new InputEventJoypadButton { ButtonIndex = JoyButton.Y });

        Task ChooseFirst() => device is Mouse mouse
            ? mouse.Click(InList("Noish"), MouseButton.Left)
            : ((Buttons)device).Accept();
    }

    private async Task CheckLongList()
    {
        await OpenGame();
        var state = _map.Battle.State;
        var guest = Home(state.Unit(1));
        var others = Enumerable.Range(0, 20).Select(i => guest with
        {
            Id = 1000 + i,
            Character = guest.Character with { Id = 1000 + i, GenerationId = i + 5, EnglishName = $"Guest {i}" },
        });
        Restart(state.WithUnits([.. state.Units, .. others]));
        var mouse = new Mouse(this);
        await mouse.OpenMapMenu();
        await mouse.ChooseOption("Units");
        Check(!TextIn(Roster).Contains("Guest 19"));
        var point = InList("Alec");
        await Tap(PhysicalKey(Key.Up));
        Check(Roster.Column == 0);
        await MoveMouse(point, Vector2.One);
        Check(Roster.Column is null && Roster.Row == 2);
        Check(Roster.FindChildren("*", "", true, false).OfType<PixelPanel>().Count(panel => panel.ThemeTypeVariation == WindowStyle.MarkedRow) == 1);
        for (var i = 0; i < 25; i++)
        {
            await mouse.Click(point, MouseButton.WheelDown);
        }

        Check(TextIn(Roster).Contains("Guest 19") && !TextIn(Roster).Contains("Sigurd"));
        await mouse.Click(InList("Guest 19"), MouseButton.Right);
        Check(Sheet.UnitId == 1019);
        await mouse.CloseSheet();
        await Tap(PhysicalKey(Key.Down));
        Check(Roster.Row == 23 && TextIn(Roster).Contains("Guest 19"));
        for (var i = 0; i < 25; i++)
        {
            await mouse.Click(point, MouseButton.WheelUp);
        }

        Check(TextIn(Roster).Contains("Sigurd"));
    }

    private async Task CheckListFits()
    {
        await OpenGame();
        var state = _map.Battle.State;
        var keyboard = new Keyboard(this);
        var guest = state.Unit(1) with { TalkTargetId = state.Unit(0).Character.Id };
        var others = Enumerable.Range(0, 14).Select(i => guest with { Id = 1000 + i, Position = new Tile(i, 0) });
        foreach (var japanese in new[] { false, true })
        {
            foreach (var color in new[] { LetterColor.Black, LetterColor.White })
            {
                Screens.Style!.UseLetters(color);
                var start = state.WithUnits([.. state.With(guest).Units, .. others]);
                Restart(japanese ? InJapanese(start) : start);
                await Tap(PhysicalKey(Key.M));
                await keyboard.ChooseOption("Units");
                foreach (var size in StyleSizes.Append(new(640, 360)))
                {
                    GetWindow().Size = size;
                    for (var page = 0; page < 3; page++)
                    {
                        Roster.Move(page - Roster.PageNow, 0);
                        await Frames(5);
                        var where = $"page {page} in {size}, {_font}, {color}, Japanese {japanese}, controls {_hasControls}";
                        if (page == 1)
                        {
                            var target = Names.Of(_map.Battle.State.Unit(0));
                            Check(LabelsIn(Roster).Count(label => label.Text == target) >= 2, $"No talk target {target}: {where}");
                        }

                        var screen = ScreenNow;
                        Check(Roster.GetGlobalRect() == screen, $"The list takes {Roster.GetGlobalRect()} of {screen}: {where}");
                        var inside = screen.Grow(-6 * PixelGrid.UnitOf(Roster));
                        foreach (var label in LabelsIn(Roster))
                        {
                            var rect = label.GetGlobalRect();
                            Check(inside.Encloses(rect) && label.Size.X >= label.GetMinimumSize().X - 0.01f && label.Size.Y >= label.GetMinimumSize().Y - 0.01f,
                                $"The list cuts {label.Text} at {rect} of {inside}: {where}");
                        }
                    }
                }

                await keyboard.Back();
            }
        }
    }
}
