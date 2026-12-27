using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>Changing the weapon from the menu of the unit.</summary>
public partial class InputCheck
{
    /// <summary>Changes it, undoes the move, saves and loads, and lets the enemies attack, with one device from beginning to end.</summary>
    private async Task CheckEquipping(Device device)
    {
        DeleteSaves();
        await OpenGame();
        var before = _map.Battle.State;
        var near = new Vector2I(52, 13);
        await device.Choose(Sigurd);
        await device.Choose(near);
        await UntilReady();
        Check(MenuText == "Wait|Equip");
        var menu = MenuText;
        await device.ChooseOption("Equip");
        Check(MenuText == "Steel sword|50|Iron lance|50" && TextOf<WeaponWindow>().StartsWith("Might|"));
        await device.Back();
        Check(MenuText == menu && _map.Units.Of(0).Tile == near && ReferenceEquals(before, _map.Battle.State));
        // The one it already has changes nothing.
        await device.ChooseOption("Equip");
        await device.ChooseOption("Steel sword");
        Check(MenuText == menu && ReferenceEquals(before, _map.Battle.State));

        // The other one goes first from now on, and the unit has neither moved nor acted.
        await device.ChooseOption("Equip");
        await device.ChooseOption("Iron lance");
        Check(MenuText == menu && _map.Units.Of(0).Tile == near && TextOf<WeaponWindow>().Length == 0);
        Check(_map.Battle.State.Unit(0) == before.Unit(0) with { EquippedSlot = 1 });
        await device.ChooseOption("Equip");
        Check(MenuText == "Iron lance|50|Steel sword|50");
        await device.Back();

        // It stays when the move is undone and when the unit is left. The game can still be saved, and leaving would lose it.
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Moving && _map.Units.Of(0).Tile == Sigurd && EquippedBy(0) == 1);
        await device.Back();
        Check(_map.Battle.Step == BattleStep.Free && EquippedBy(0) == 1);
        await device.OpenMapMenu();
        await device.ChooseOption("Return to title");
        Check(MenuText == "What you did since the last save will be lost.|Keep playing|Return to title");
        await device.ChooseOption("Keep playing");
        await device.ChooseOption("Save");
        await device.ChooseSlot(1);
        await UntilReady();
        await device.OpenMapMenu();
        await device.ChooseOption("Return to title");
        await Frames(2);
        await device.ChooseInTitle("Continue");
        await GoToBattle();
        Check(EquippedBy(0) == 1);

        // The weapons to attack with follow the change too.
        await device.Choose(Sigurd);
        await device.Choose(new Vector2I(52, 14));
        await UntilReady();
        foreach (var (chosen, weapons) in new[]
            {
                ("Steel sword", "Steel sword|50|Iron lance|50"), ("Iron lance", "Iron lance|50|Steel sword|50"),
            })
        {
            await device.ChooseOption("Equip");
            await device.ChooseOption(chosen);
            await device.ChooseOption("Attack");
            Check(MenuText == weapons);
            await device.Back();
        }

        await device.Back();

        // He answers the enemies with it.
        await device.Choose(near);
        await UntilReady();
        await device.ChooseOption("Wait");
        await UntilReady();
        await EndTurn(device);
        Check(_map.Battle.State.Unit(0) is { EquippedSlot: 1, Inventory: [{ UsesLeft: 50 }, { UsesLeft: < 50 }] });
        DeleteSaves();
    }

    /// <summary>In the second move, and in all the menus of the home castle.</summary>
    private async Task CheckEquippingElsewhere()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        await keyboard.Choose(Sigurd);
        await keyboard.Choose(Barbarian);
        await keyboard.Accept();
        await UntilReady();
        await keyboard.Choose(new Vector2I(52, 13));
        await UntilReady();
        Check(MenuText == "Wait|Equip");
        await EquipOther(0);
        await keyboard.Back();
        Check(_map.Battle.Step == BattleStep.Moving && _map.Units.Of(0).Tile == new Vector2I(51, 13));
        Check(_map.Battle.State.Unit(0) is { EquippedSlot: 1, CantoMovement: not null });

        // On his post. He can only use swords, so he gets another like his.
        var arden = state.Unit(ArdenId);
        arden = arden with { Inventory = [.. arden.Inventory, .. arden.Inventory] };
        Restart(state.With(arden));
        await keyboard.Choose(Post);
        Check(MenuText == "Sortie|Wait|Equip|Enter");
        await EquipOther(ArdenId);
        await keyboard.Back();
        Check(_map.Battle.Step == BattleStep.Free && _map.Units.Of(ArdenId).Tile == Post && EquippedBy(ArdenId) == 1);

        // At the gate, and in his place before he guards.
        var outside = arden with { Position = new Tile(60, 14) };
        Restart(state.With(outside));
        await keyboard.Choose(new Vector2I(60, 14));
        await keyboard.Choose(HomeGate);
        await UntilReady();
        Check(MenuText == "Enter|Guard|Equip");
        await EquipOther(ArdenId);
        await keyboard.ChooseOption("Guard");
        Check(MenuText == "Wait|Equip");
        await EquipOther(ArdenId);
        Check(_map.Units.Of(ArdenId).Tile == Post);
        await keyboard.Back();
        Check(_map.Battle.Step == BattleStep.Free && _map.Battle.State.Unit(ArdenId) == outside);

        // After he fights at the gate, where he can only go in or guard.
        Restart(state.With(arden with { Position = new Tile(60, 12), CantoMovement = 0, MustLeaveGate = true }));
        await keyboard.Choose(HomeGate);
        Check(MenuText == "Enter|Guard|Equip");
        await EquipOther(ArdenId);
        await keyboard.Back();
        Check(MenuText == "Enter|Guard|Equip");
        await keyboard.ChooseOption("Guard");
        await keyboard.ChooseOption("Wait");
        await UntilReady();
        Check(_map.Battle.State.Unit(ArdenId) is { EquippedSlot: 1, HasActed: true, Position: { X: 60, Y: 10 } });

        // From inside, even with someone at the gate.
        var alec = state.Unit(2) with { Position = new Tile(60, 12) };
        Restart(state.With(alec).With(arden with
        {
            Position = new Tile(60, 12),
            InsideCastle = state.Armies[ChapterData.PlayerArmy].HomeCastle,
        }));
        await keyboard.Choose(CastleWall);
        await keyboard.ChooseSeat(4);
        await keyboard.ChooseCommand("Guard");
        Check(MenuText == "Wait|Equip");
        await EquipOther(ArdenId);
        await keyboard.Back();
        Check(_map.Battle.Step == BattleStep.Castle && EquippedBy(ArdenId) == 1 && !_map.Units.Has(ArdenId));

        async Task EquipOther(int unit)
        {
            var (options, equipped) = (MenuText, EquippedBy(unit));
            await keyboard.ChooseOption("Equip");
            await Tap(PhysicalKey(Key.Down));
            await keyboard.Accept();
            Check(MenuText == options && EquippedBy(unit) == 1 - equipped);
        }
    }

    private int? EquippedBy(int unit) => _map.Battle.State.Unit(unit).EquippedSlot;
}
