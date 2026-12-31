using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Menus;

namespace Fe4.Game.Play;

/// <summary>Something that a button does now.</summary>
/// <param name="Row">Where the names of its buttons come from.</param>
/// <param name="Text">What it does.</param>
/// <param name="IsAvailable">Whether it does it now. If not, it is not seen, but it keeps its place so that the others stay in theirs.</param>
/// <param name="Others">What the same button does elsewhere in the same step, which takes the same place.</param>
public sealed record ControlHint(ControlRow Row, string Text, bool IsAvailable = true, params string[] Others)
{
    /// <summary>Whether only the buttons do it, and not the mouse.</summary>
    public bool IsNotForMouse { get; init; }

    public string? ButtonOf(InputDevice device) => IsNotForMouse && device == InputDevice.Mouse ? null : Row.Short.For(device);

    public bool Equals(ControlHint? other) => other is not null && Row == other.Row && Text == other.Text
        && IsAvailable == other.IsAvailable && IsNotForMouse == other.IsNotForMouse;

    public override int GetHashCode() => HashCode.Combine(Row, Text, IsAvailable, IsNotForMouse);
}

/// <summary>What each button does now. It only tells what the rest of this class would do with it.</summary>
public partial class BattleControl
{
    private const string Choosing = "Choose";

    /// <summary>What the player can do now, but not how to move, which is always the same. Empty while there is a conversation or an event.</summary>
    /// <param name="device">What the player uses. The mouse can be where there is nothing.</param>
    public IReadOnlyList<ControlHint> HintsFor(InputDevice device)
    {
        // Out of the map, a click chooses nothing.
        var isOut = device == InputDevice.Mouse && _map.Camera.Mouse is { } mouse && _map.Camera.TileUnder(mouse) is null;
        Tile? place = isOut ? null : CursorTile;
        return Step switch
        {
            BattleStep.Busy when Playback.Scene.IsInEvent || Playback.Scene.Conversation is not null => [],
            BattleStep.Busy => [new(ControlsScreen.Hurry, "Speed up", Playback.CanHurry), Danger(null)],
            BattleStep.Free =>
            [
                Accepting(place is { } tile ? WhatChoosingDoes(tile) : null, Choosing, "See range", "Castle", "Menu"),
                new(ControlsScreen.OpenMenu, "Menu"),
                new(ControlsScreen.NextUnit, "Next unit", ReadyStops.NextTo(State, CursorTile, _lastStop, 1) is not null),
                Danger(place),
                Sheet(place),
            ],
            BattleStep.Looking => [new(ControlsScreen.GoBack, "Back"), Danger(place), Sheet(place, isForMouse: false)],
            BattleStep.Moving =>
            [
                Accepting(place is { } tile ? WhatGoingDoes(tile) : null, "Go here", "Attack", "Heal"),
                new(ControlsScreen.GoBack, IsInCanto ? "Stay here" : "Back"),
                Danger(place),
            ],
            BattleStep.Menu =>
            [
                new(ControlsScreen.ChooseInMenu, _menu!.CanChange ? "Change" : Choosing, _menu.CanChoose, Choosing),
                new(ControlsScreen.GoBack, "Back", CanGoBackFromMenu),
                .. If(_menu.HasChanges, new ControlHint(ControlsScreen.ChangeOption, "Other value", _menu.CanChange)),
                .. If(_menu.HasUnits, new ControlHint(ControlsScreen.SeeUnitInCastle, "See unit", _menu.IsOfUnits)),
                Danger(null),
            ],
            BattleStep.Castle =>
            [
                new(ControlsScreen.ChooseInMenu, Choosing, _castle!.CanAccept),
                new(ControlsScreen.GoBack, "Back"),
                new(ControlsScreen.OpenMenu, "Menu", !_castle.IsChoosingCommand),
                new(ControlsScreen.ChangeTab, "Other unit", _castle.CanJump),
                new(ControlsScreen.SeeUnitInCastle, "See unit", _castle.HasGuest),
            ],
            BattleStep.Town =>
            [
                new(ControlsScreen.ChooseInMenu, Choosing, _town!.CanAccept),
                new(ControlsScreen.GoBack, _town.IsAsking ? "Back" : "Leave", true, "Leave"),
                new(ControlsScreen.ChangeTab, "Other service"),
            ],
            BattleStep.Sheet => [new(ControlsScreen.GoBack, "Back"), new(ControlsScreen.ChangeTab, "Other unit", _sheet!.CanJump)],
            BattleStep.Saves => [new(ControlsScreen.ChooseInMenu, Choosing, _saves!.CanAccept), new(ControlsScreen.GoBack, "Back")],
            BattleStep.Controls => [new(ControlsScreen.GoBack, "Back"), new(ControlsScreen.ChangeTab, "Other page")],
            BattleStep.Forecast =>
            [
                new(ControlsScreen.Attack, "Attack"),
                new(ControlsScreen.GoBack, "Back"),
                new(_isDirect ? ControlsScreen.ChangeWeaponInModern : ControlsScreen.ChangeWeaponInClassic, "Weapon", AttacksOnTarget.Length > 1),
                .. If(!_isDirect, new ControlHint(ControlsScreen.ChangeEnemyInClassic, "Enemy", AttacksWithWeapon.Length > 1)),
                Danger(null),
            ],
            BattleStep.EndingTurn =>
            [
                new(ControlsScreen.ChooseInMenu, "End turn", _endTurnNotice!.IsAnswered) { IsNotForMouse = true },
                new(ControlsScreen.GoBack, "Cancel", _endTurnNotice.IsAnswered),
            ],
            BattleStep.Over when State.Outcome == BattleOutcome.Won => [new(ControlsScreen.ChooseInMenu, "Menu")],
            _ => [],
        };

        static ControlHint[] If(bool condition, ControlHint hint) => condition ? [hint] : [];

        static ControlHint Accepting(string? text, params string[] others) =>
            new(ControlsScreen.ChooseOnMap, text ?? others[0], text is not null, others);
    }

    /// <summary>Tells what choosing a tile does with nobody chosen, or null for nothing. See <see cref="Choose"/>.</summary>
    private string? WhatChoosingDoes(Tile tile) => State.UnitAt(tile) is not { } unit
        ? Castles.IsAtHome(State, tile, ChapterData.PlayerArmy) ? "Castle" : "Menu"
        : UnitChoices.CanAct(State, unit) ? Choosing
        : CanLookAt(unit) ? "See range"
        : null;

    /// <summary>The same for the tile where the chosen unit may go. See <see cref="GoTo"/>.</summary>
    private string? WhatGoingDoes(Tile tile) => _choices!.CanEndAt(tile) ? "Go here"
        : AttacksOn(tile).Count > 0 ? "Attack"
        : HealsOn(tile).Count > 0 ? "Heal"
        : null;

    /// <param name="tile">Where the player points, or null if that does not matter.</param>
    private ControlHint Danger(Tile? tile)
    {
        const string All = "Danger zone";
        const string Mark = "Mark";
        const string Unmark = "Unmark";
        return tile is { } place && EnemyToMark(VectorOf(place)) is { } enemy
            ? new(ControlsScreen.MarkEnemy, _marks.UnitIds.Contains(enemy.Id) ? Unmark : Mark, true, All)
            : new(ControlsScreen.SwitchDanger, All, HasDanger, Mark, Unmark);
    }

    private ControlHint Sheet(Tile? tile, bool isForMouse = true) =>
        new(ControlsScreen.SeeUnit, "See unit", tile is { } place && State.UnitAt(place) is not null) { IsNotForMouse = !isForMouse };
}
