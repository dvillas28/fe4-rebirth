using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Core.Rules;
using Fe4.Game.Menus;

namespace Fe4.Game.Play;

/// <summary>What each button does now. It only tells what the rest of this class would do with it.</summary>
public partial class BattleControl
{
    private const string Choosing = "Choose";

    /// <summary>What the player can do now, but not how to move, which is always the same. Empty while there is a conversation or an event.</summary>
    /// <remarks>A new screen of its own only has to be <see cref="IHinted"/> and in <see cref="Screen"/>.</remarks>
    /// <param name="device">What the player uses. The mouse can be where there is nothing.</param>
    public IReadOnlyList<ControlHint> HintsFor(InputDevice device)
    {
        // Out of the map, a click chooses nothing.
        var isOut = device == InputDevice.Mouse && _map.Camera.Mouse is { } mouse && _map.Camera.TileUnder(mouse) is null;
        Tile? place = isOut ? null : CursorTile;
        return Step switch
        {
            BattleStep.Busy when Playback.Scene.IsInEvent || Playback.Scene.Conversation is not null => [],
            BattleStep.Busy => [new(ControlsScreen.Hurry, "Speed up", Playback.CanHurry), .. Danger(null)],
            BattleStep.Free =>
            [
                Accepting(place is { } tile ? WhatChoosingDoes(tile) : null, Choosing, "See range", "Castle", "Menu"),
                new(ControlsScreen.OpenMenu, "Menu"),
                Jump(),
                .. Danger(place),
                Sheet(place),
            ],
            BattleStep.Looking => [new(ControlsScreen.GoBack, "Back"), .. Danger(place), Sheet(place) with { IsNotForMouse = true }],
            BattleStep.Moving =>
            [
                Accepting(place is { } tile ? WhatGoingDoes(tile) : null, "Go here", "Attack", "Heal"),
                new(ControlsScreen.GoBack, IsInCanto ? "Stay here" : "Back"),
                .. Danger(place),
            ],
            BattleStep.Menu => [.. _menu!.Hints.Where(hint => hint.Row != ControlsScreen.GoBack || CanGoBackFromMenu), .. Danger(null)],
            BattleStep.Forecast =>
            [
                new(ControlsScreen.Attack, "Attack"),
                new(ControlsScreen.GoBack, "Back"),
                .. _isDirect
                    ? If(AttacksOnTarget.Length > 1, new ControlHint(ControlsScreen.ChangeWeaponInModern, "Weapon"))
                    : [
                        new ControlHint(ControlsScreen.ChangeWeaponInClassic, "Weapon", AttacksOnTarget.Length > 1),
                        .. If(_attacks.Any(attack => attack.TargetId != _attacks[0].TargetId), new ControlHint(ControlsScreen.ChangeEnemyInClassic, "Enemy", AttacksWithWeapon.Length > 1)),
                    ],
                .. Danger(null),
            ],
            BattleStep.EndingTurn =>
            [
                new(ControlsScreen.ChooseInMenu, "End turn", _endTurnNotice!.IsAnswered) { IsNotForMouse = true },
                new(ControlsScreen.GoBack, "Cancel", _endTurnNotice.IsAnswered),
            ],
            BattleStep.Over when State.Outcome == BattleOutcome.Won => [new(ControlsScreen.ChooseInMenu, "Menu")],
            _ when Screen is { } screen => screen.Hints,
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

    /// <summary>The next unit, or the one before if only that button takes the cursor somewhere else. See <see cref="JumpToUnit"/>.</summary>
    private ControlHint Jump()
    {
        const string Next = "Next unit";
        const string Previous = "Previous unit";
        return !Moves(1) && Moves(-1)
            ? new(ControlsScreen.PreviousUnit, Previous, true, Next)
            : new(ControlsScreen.NextUnit, Next, Moves(1), Previous);

        bool Moves(int step) => ReadyStops.NextTo(State, CursorTile, _lastStop, step) is { } stop && stop.Tile != CursorTile;
    }

    /// <summary>What fills the screen, if something does.</summary>
    private IHinted? Screen => (IHinted?)_castle ?? (IHinted?)_town ?? (IHinted?)_sheet ?? (IHinted?)_list ?? (IHinted?)_saves ?? _controls;

    /// <summary>Empty while there is no zone.</summary>
    /// <param name="tile">Where the player points, or null if that does not matter.</param>
    private ControlHint[] Danger(Tile? tile)
    {
        const string All = "Danger zone";
        const string Mark = "Mark";
        const string Unmark = "Unmark";
        return !HasDanger ? []
            : tile is { } place && EnemyToMark(VectorOf(place)) is { } enemy
                ? [new(ControlsScreen.MarkEnemy, _marks.UnitIds.Contains(enemy.Id) ? Unmark : Mark, true, All)]
            : [new(ControlsScreen.SwitchDanger, All, true, Mark, Unmark)];
    }

    private ControlHint Sheet(Tile? tile) => new(ControlsScreen.SeeUnit, "See unit", tile is { } place && State.UnitAt(place) is not null);
}
