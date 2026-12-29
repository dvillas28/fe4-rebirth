using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Play;
using Fe4.Game.Style;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>How the castle and the town look, on the screens of the original.</summary>
public partial class InputCheck
{
    /// <summary>A drawing never changes its shape. One that does not fit loses the same at each side.</summary>
    private async Task CheckLargeDrawings()
    {
        await OpenGame();
        var pictures = Screens.Style!.Screens;
        foreach (var name in new[] { "courtyard", "town" })
        {
            using var whole = pictures.Compose(pictures[name], new Vector2I(ScreenData.Width, ScreenData.Height), ScreenLayout.Drawing);
            using var low = pictures.Compose(pictures[name], new Vector2I(ScreenData.Width + 20, 144), ScreenLayout.Drawing);
            using var seen = low.GetRegion(new Rect2I(10, 0, ScreenData.Width, 144));
            using var expected = whole.GetRegion(new Rect2I(0, 40, ScreenData.Width, 144));
            Check(seen.GetData().AsSpan().SequenceEqual(expected.GetData()), $"{name} is not the same when it does not fit");

            var backdrop = new ScreenBackdrop(pictures, pictures[name], _ => ScreenLayout.Drawing) { LeastLines = 130 };
            AddChild(backdrop);
            foreach (var (size, scale) in new[]
                {
                    (new Vector2I(1280, 720), 5), (new(1680, 720), 5), (new(844, 390), 3), (new(1024, 768), 4), (new(1366, 768), 5),
                    (new(1511, 647), 4), (new(2400, 1080), 8), (new(640, 360), 2),
                })
            {
                GetWindow().Size = size;
                await Frames(2);
                var taken = backdrop.PixelUnit * GetViewport().GetFinalTransform().Scale.X;
                Check(Math.Abs(taken - scale) < 0.001f, $"A pixel of {name} takes {taken} in {size}, and not {scale}");
            }

            backdrop.Free();
        }
    }

    /// <summary>With everyone inside, nothing is cut or over something else, and nobody is on the carpet.</summary>
    private async Task CheckCastleFits()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        // As long as the longest names of those who can sit there.
        var english = _map.Battle.State;
        var noish = english.Unit(1);
        english = english.With(noish with { Character = noish.Character with { EnglishName = "Johalvier", JapaneseName = "ミデェール" } });
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await Frames(3);
            foreach (var isJapanese in new[] { false, true })
            {
                Restart(WithFullCastle(isJapanese ? InJapanese(english) : english));
                await keyboard.Choose(HomeGate);
                Check(Castle.SeatPlaces.Count == CastleSeatData.SeatCount);
                // The one that can do the most.
                await keyboard.ChooseSeat(5);
                await CheckCastlePlaces($"{size}, {(isJapanese ? "Japanese" : "English")}");
                await keyboard.Back();
                await keyboard.Back();
            }
        }

        // With it open, the screen can change its shape.
        Restart(WithFullCastle(english));
        await keyboard.Choose(HomeGate);
        await keyboard.ChooseSeat(5);
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await CheckCastlePlaces($"it changed to {size}");
        }

        await keyboard.Back();
        await keyboard.Back();
    }

    private async Task CheckCastlePlaces(string where)
    {
        await Frames(4);
        var screen = GetViewport().GetVisibleRect();
        Check(Castle.GetGlobalRect() == screen, $"The castle takes {Castle.GetGlobalRect()} of {screen}: {where}");
        Check(Castle.Aisles.Count == CastleSeatData.Rows);
        // As wide as the carpet at the first rows. It gets a few pixels wider below, only under the edge of the plates.
        var carpet = 48 * Castle.GetChildren().OfType<ScreenBackdrop>().Single().PixelUnit;
        foreach (var aisle in Castle.Aisles)
        {
            Check(Math.Abs(aisle.Size.X - carpet) <= 1, $"The carpet takes {carpet}, and between the seats there are {aisle.Size.X}: {where}");
            Check(Math.Abs(aisle.GetCenter().X - screen.GetCenter().X) <= 1, $"The carpet is at {aisle}: {where}");
        }

        var bars = Castle.BarPlaces;
        Check(bars.Count == 2 && bars.All(screen.Encloses));
        foreach (var seat in Castle.SeatPlaces)
        {
            Check(screen.Encloses(seat) && !bars.Any(bar => bar.Intersects(seat)), $"A seat is at {seat}: {where}");
            Check(
                Castle.Aisles.All(aisle => seat.End.X <= aisle.Position.X + 1 || seat.Position.X >= aisle.End.X - 1),
                $"A seat at {seat} is on the carpet: {where}");
        }

        CheckTexts(Castle, label => bars.Concat(Castle.SeatPlaces).FirstOrDefault(place => place.HasPoint(label.GetGlobalRect().GetCenter())), where);
    }

    /// <summary>In each service, while it asks and with a full inventory, nothing is cut or goes out of its frame.</summary>
    private async Task CheckTownFits()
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
                await OpenFullTown(keyboard, isJapanese ? InJapanese(english) : english);
                foreach (var tab in Enum.GetValues<TownTab>())
                {
                    var where = $"{tab} in {size}, {(isJapanese ? "Japanese" : "English")}";
                    await keyboard.ChooseTab(tab);
                    await CheckTownPlaces(where);
                    if (tab is TownTab.Repair or TownTab.Buy or TownTab.Sell)
                    {
                        await keyboard.Accept();
                        Check(Town.IsAsking, $"It does not ask: {where}");
                        await CheckTownPlaces($"asking, {where}");
                        await keyboard.Back();
                    }
                }

                // The longest of what it says.
                await keyboard.ChooseTab(TownTab.Repair);
                await keyboard.Accept();
                await keyboard.Accept();
                Check(Town.Done != "" && Town.Message != " ");
                await CheckTownPlaces($"after repairing in {size}");
                await keyboard.LeaveTown();
                await keyboard.Back();
                await keyboard.Back();

                // With the seven that he can carry, there is no room for another one, and it says so.
                await OpenFullTown(keyboard, isJapanese ? InJapanese(english) : english, items: 7);
                foreach (var tab in new[] { TownTab.Buy, TownTab.TakeOut })
                {
                    await keyboard.ChooseTab(tab);
                    Check(Town.Message.EndsWith(" cannot carry anything else"), $"It says \"{Town.Message}\"");
                    await CheckTownPlaces($"{tab} without room in {size}, {(isJapanese ? "Japanese" : "English")}");
                }

                await keyboard.LeaveTown();
                await keyboard.Back();
                await keyboard.Back();
            }
        }
    }

    /// <summary>With the town open, the screen can change its shape. Also in one without services, which shows its street.</summary>
    private async Task CheckTownInAnotherSize()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        await OpenFullTown(keyboard, state);
        await keyboard.Accept();
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await CheckTownPlaces($"it changed to {size}");
        }

        await OpenGame();
        // Evans has no services.
        var gate = VectorOf(BattleState.EntranceOf(state.Locations.Single(place => place.Id == 2)));
        Restart(state.WithCastleOwner(2, 0).With(state.Unit(1) with { Position = new Tile(gate.X, gate.Y + 1) }));
        await keyboard.Choose(gate + Vector2I.Down);
        await keyboard.Choose(gate);
        await UntilReady();
        await keyboard.ChooseOption("Enter");
        await UntilReady();
        Check(Town.Message == "This town has no repair shop");
        foreach (var size in StyleSizes)
        {
            GetWindow().Size = size;
            await Frames(4);
            var screen = GetViewport().GetVisibleRect();
            CheckTexts(Town, _ => screen, $"a town without services, {size}");
        }
    }

    private async Task CheckTownPlaces(string where)
    {
        await Frames(4);
        var screen = GetViewport().GetVisibleRect();
        Check(Town.GetGlobalRect() == screen, $"The town takes {Town.GetGlobalRect()} of {screen}: {where}");
        // Where the frames of the background are, from its pins. Their borders take 6 pixels.
        var unit = PixelGrid.UnitOf(Town);
        var layout = Town.LayoutNow;
        var (column, header, gold) = (layout.Columns.Single().To * unit, layout.Lines[0].To * unit, layout.Lines[1].To * unit);
        Rect2[] frames =
        [
            Between(0, 0, column - (24 * unit), header),
            Between(column - (16 * unit), 8 * unit, screen.Size.X, header),
            Between(0, header, column, gold),
            Between(0, gold, column, screen.Size.Y),
            Between(column, header, screen.Size.X, screen.Size.Y),
        ];
        var list = Town.FindChildren("*", "ScrollContainer", true, false).Cast<ScrollContainer>().Single();
        Check(frames[4].Grow(-6 * unit).Grow(0.5f).Encloses(list.GetGlobalRect()), $"The list is at {list.GetGlobalRect()}: {where}");
        CheckTexts(
            Town,
            label => list.IsAncestorOf(label)
                ? list.GetChild<Control>(0).GetGlobalRect()
                : frames.Single(frame => frame.HasPoint(label.GetGlobalRect().GetCenter())).Grow(label.GetGlobalRect().GetCenter() < frames[0].End ? 0 : -2 * unit),
            where);

        static Rect2 Between(float left, float top, float right, float bottom) => new(left, top, right - left, bottom - top);
    }

    /// <param name="placeOf">Where each text has to be.</param>
    private void CheckTexts(Control window, Func<Label, Rect2> placeOf, string where)
    {
        var labels = LabelsIn(window).Where(label => label.IsVisibleInTree() && label.Text.Trim() != "").ToArray();
        Check(labels.Length > 0);
        foreach (var label in labels)
        {
            var text = label.GetGlobalRect();
            Check(placeOf(label).Grow(0.5f).Encloses(text), $"\"{label.Text}\" takes {text}, out of {placeOf(label)}: {where}");
            Check(
                label.Size.X >= label.GetMinimumSize().X - 0.01f && label.Size.Y >= label.GetMinimumSize().Y - 0.01f && !label.ClipText,
                $"\"{label.Text}\" is cut: {where}");
            var over = labels.FirstOrDefault(other => other != label && other.GetGlobalRect().Grow(-1).Intersects(text.Grow(-1)));
            Check(over is null, $"\"{label.Text}\" is over \"{over?.Text}\": {where}");
        }
    }

    /// <summary>The dark backgrounds always have white letters, and the light frames, those that the player chose.</summary>
    private async Task CheckCastleLetters()
    {
        await OpenGame();
        var style = Screens.Style!;
        var pictures = style.Screens;
        var dark = style.ThemeOf(WindowLook.DarkScreen, null);
        var white = dark.GetColor("font_color", nameof(Label));
        var state = _map.Battle.State;
        var keyboard = new Keyboard(this);
        foreach (var letters in Enum.GetValues<LetterColor>())
        {
            style.UseLetters(letters);
            Check(dark.GetColor("font_color", nameof(Label)) == white && white == Colors.White);
            Restart(WithFullCastle(state));
            await keyboard.Choose(HomeGate);
            await keyboard.ChooseSeat(5);
            var light = style.ThemeOf(WindowLook.Screen, null).GetColor("font_color", nameof(Label));
            Check((light == white) == (letters == LetterColor.White));
            foreach (var label in LabelsIn(Castle).Where(label => label.ThemeTypeVariation == ""))
            {
                var isInBar = Castle.BarPlaces.Any(bar => bar.Encloses(label.GetGlobalRect()));
                Check(label.GetThemeColor("font_color") == (isInBar ? light : white), $"\"{label.Text}\" has other letters with {letters}");
            }

            await keyboard.Back();
            await keyboard.Back();
        }

        style.UseLetters(LetterColor.White);
        foreach (var name in new[] { "courtyard", "town", "repair", "secondhand", "depot" })
        {
            using var image = pictures.Compose(pictures[name], new Vector2I(ScreenData.Width, ScreenData.Height), ScreenLayout.Drawing);
            var tones = Enumerable.Range(0, image.GetWidth() * image.GetHeight()).Select(i => image.GetPixel(i % image.GetWidth(), i / image.GetWidth()));
            // Behind who is in the castle there is a dark plate. In the town, the drawing has only a name in white.
            if (name == "courtyard")
            {
                var plate = ((StyleBoxFlat)dark.GetStylebox("panel", WindowStyle.Plate)).BgColor;
                tones = tones.Select(tone => tone.Blend(plate));
            }

            if (name != "town")
            {
                CheckContrast(dark, [.. tones.Distinct()], $"the screen {name}");
            }
        }
    }

    /// <param name="items">How many he carries. By default, there is still room to buy one.</param>
    private async Task OpenFullTown(Keyboard keyboard, BattleState state, int items = 6)
    {
        var noish = state.Unit(1);
        var item = noish.Inventory[0] with { UsesLeft = 1, Kills = 100 };
        Restart(state
            .WithSecondhandStock([.. Enumerable.Range(1, 20).Select(number => item with { Number = number })])
            .With(Home(noish) with
            {
                Inventory = [.. Enumerable.Range(21, items).Select(number => item with { Number = number })],
                StoredItems = [.. Enumerable.Range(31, 8).Select(number => item with { Number = number })],
                EquippedSlot = 0,
                // For all that one lacks, and then for a part of the next.
                Gold = 49999,
            }));
        await keyboard.Choose(HomeGate);
        await keyboard.ChooseSeat(5);
        await keyboard.ChooseCommand("Town");
    }

    /// <summary>Someone in each seat, and some of them have already acted.</summary>
    private static BattleState WithFullCastle(BattleState state)
    {
        var models = new[] { state.Unit(0), state.Unit(1), state.Unit(2), state.Unit(ArdenId) };
        var guests = Enumerable.Range(0, CastleSeatData.SeatCount).Select(i => Home(models[i % models.Length]) with
        {
            Id = 1000 + i,
            HasActed = i % 5 == 3,
            Character = models[i % models.Length].Character with { Id = 1000 + i, GenerationId = i + 1 },
        });
        return state.WithUnits(state.Units.Where(unit => unit.Army != 0).Concat(guests));
    }
}
