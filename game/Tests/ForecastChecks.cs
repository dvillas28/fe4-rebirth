using Fe4.Core.Battle;
using Fe4.Core.Data;
using Fe4.Game.Play;
using Godot;

namespace Fe4.Game.Tests;

/// <summary>Changing the weapon and the enemy in the forecast.</summary>
public partial class InputCheck
{
    // From where Sigurd attacks, and the enemies around: one on each side and another behind the first.
    private static readonly Vector2I Woods = new(52, 14);
    private static readonly Vector2I Below = new(52, 15);
    private static readonly Vector2I Far = new(50, 14);

    private string TargetText => $"{_map.Cursor.Tile}|{WeaponShown}";

    private string WeaponShown => new[] { "Steel sword", "Iron lance", "Javelin", "Flame sword", "Elfire" }
        .Single(name => LabelsIn(_map.Interface.GetChildren().OfType<ForecastWindow>().Single(window => window.Visible))
            .Any(label => label.Text == name));

    private bool OffersWeapons => ForecastText.Contains('›');

    /// <summary>With the enemy chosen from the menus: the weapons that reach it, and the enemies that the weapon reaches.</summary>
    private async Task CheckClassicForecast(Device device)
    {
        await OpenGame();
        PlaceEnemies();
        var before = _map.Battle.State;
        await GoToWoods();
        var menu = MenuText;
        await device.ChooseOption("Attack");
        Check(MenuText == "Steel sword|50|Iron lance|50|Javelin|50");
        await device.ChooseOption("Steel sword");

        // The sword only reaches those at its side.
        Check(TargetText == $"{Below}|Steel sword" && OffersWeapons);
        await device.ChangeTarget(true, Barbarian);
        Check(TargetText == $"{Barbarian}|Steel sword");
        if (device is not Mouse)
        {
            await device.ChangeTarget(true, Below);
            Check(TargetText == $"{Below}|Steel sword");
            await device.ChangeTarget(false, Barbarian);
            Check(TargetText == $"{Barbarian}|Steel sword");
        }

        // Every weapon reaches this one, and it goes around in the order of the list.
        await device.ChangeWeapon(true);
        Check(TargetText == $"{Barbarian}|Iron lance");
        await device.ChangeWeapon(true);
        Check(TargetText == $"{Barbarian}|Javelin");
        await device.ChangeWeapon(true);
        Check(TargetText == $"{Barbarian}|Steel sword");
        await device.ChangeWeapon(false);
        Check(TargetText == $"{Barbarian}|Javelin");

        // The weapon stays with another enemy, and with it the one behind is in reach. Nothing else reaches it.
        await device.ChangeTarget(false, Far);
        Check(TargetText == $"{Far}|Javelin" && !OffersWeapons);
        if (device is not Mouse)
        {
            await device.ChangeWeapon(true);
            Check(TargetText == $"{Far}|Javelin");
        }

        await device.ChangeTarget(false, Below);
        Check(TargetText == $"{Below}|Javelin" && OffersWeapons);

        // The unit has not left its tile, and going back is still one step, without the weapon that was only looked at.
        Check(_map.Units.Of(0).Tile == Woods && _map.Units.GhostTile is null);
        await device.Back();
        Check(MenuText == menu && _map.Units.Of(0).Tile == Woods && ReferenceEquals(before, _map.Battle.State));
        await device.ChooseOption("Attack");
        Check(MenuText == "Steel sword|50|Iron lance|50|Javelin|50");
        await device.ChooseOption("Steel sword");
        if (device is Mouse)
        {
            // The sword does not reach it, so it is as a click elsewhere.
            await device.ChangeTarget(true, Far);
            Check(MenuText == menu && ReferenceEquals(before, _map.Battle.State));
            await device.ChooseOption("Attack");
            await device.ChooseOption("Steel sword");
        }

        // It attacks from there with what is shown, which is what it has from then on.
        await device.ChangeWeapon(false);
        await device.ChangeTarget(true, Far);
        Check(TargetText == $"{Far}|Javelin");
        await device.Confirm(Far);
        await UntilReady();
        var sigurd = _map.Battle.State.Unit(0);
        Check(sigurd is { Position: { X: 52, Y: 14 }, EquippedSlot: 2 });
        Check(sigurd.Inventory is [{ UsesLeft: 50 }, { UsesLeft: 50 }, { UsesLeft: < 50 }]);

        async Task GoToWoods()
        {
            await device.Choose(Sigurd);
            await device.Choose(Woods);
            await UntilReady();
        }
    }

    /// <summary>With the enemy chosen right away, all the arrows change the weapon, and each weapon goes to its own tile.</summary>
    private async Task CheckModernForecast(Device device)
    {
        await OpenGame();
        PlaceEnemies();
        var before = _map.Battle.State;
        await device.Choose(Sigurd);
        await device.Choose(Barbarian);
        Check(_map.Cursor.Tile == Barbarian && OffersWeapons);
        var first = WeaponShown;
        var seen = new HashSet<string>();
        for (var i = 0; i < 3; i++)
        {
            seen.Add(WeaponShown);
            await device.ChangeWeapon(true);
            Check(_map.Cursor.Tile == Barbarian);
            // The javelin is thrown from farther away, and the others need him at its side.
            var way = (_map.Units.GhostTile ?? Sigurd) - Barbarian;
            Check(Math.Abs(way.X) + Math.Abs(way.Y) == (WeaponShown == "Javelin" ? 2 : 1));
        }

        Check(seen.Count == 3 && WeaponShown == first);
        if (device is Mouse)
        {
            // Only a click changes the enemy.
            await device.ChangeTarget(true, Below);
            Check(_map.Cursor.Tile == Below && OffersWeapons);
        }
        else
        {
            await device.ChangeTarget(true, Barbarian);
            Check(_map.Cursor.Tile == Barbarian && WeaponShown != first);
            await device.ChangeTarget(false, Barbarian);
            Check(_map.Cursor.Tile == Barbarian && WeaponShown == first);
        }

        await device.Back();
        Check(_map.Battle.Step == BattleStep.Moving && ReferenceEquals(before, _map.Battle.State));
    }

    /// <summary>Whoever guards the castle can assault the one at the gate, and an attack from afar is another option of the menu.</summary>
    private async Task CheckForecastAtCastle()
    {
        await OpenGame();
        var keyboard = new Keyboard(this);
        var state = _map.Battle.State;
        var foe = state.UnitAt(new Tile(Barbarian.X, Barbarian.Y))! with { Position = new Tile(HomeGate.X, HomeGate.Y) };
        var arden = state.Unit(ArdenId) with { Inventory = [Weapon("Steel sword")] };
        Restart(state.With(foe).With(arden));
        await keyboard.Choose(Post);
        await keyboard.ChooseOption("Assault");
        await keyboard.ChooseOption("Steel sword");
        Check(TargetText == $"{HomeGate}|Steel sword" && !OffersWeapons);
        await keyboard.ChangeWeapon(true);
        await keyboard.ChangeTarget(true, HomeGate);
        Check(TargetText == $"{HomeGate}|Steel sword");

        Restart(state.With(foe).With(arden with { Inventory = [Weapon("Steel sword"), Weapon("Flame sword")] }));
        await keyboard.Choose(Post);
        await keyboard.ChooseOption("Attack");
        await keyboard.ChooseOption("Flame sword");
        // From afar it casts its spell. In an assault, it is a sword like the other.
        Check(TargetText == $"{HomeGate}|Elfire" && !OffersWeapons);
        await keyboard.Back();
        await keyboard.ChooseOption("Assault");
        await keyboard.ChooseOption("Steel sword");
        Check(OffersWeapons);
        await keyboard.ChangeWeapon(true);
        Check(TargetText == $"{HomeGate}|Flame sword");
        await keyboard.Accept();
        await UntilReady();
        Check(_map.Battle.State.Unit(ArdenId) is { Position: { X: 60, Y: 10 }, EquippedSlot: 1, Inventory: [{ UsesLeft: 50 }, { UsesLeft: < 50 }] });
    }

    private void PlaceEnemies()
    {
        var state = _map.Battle.State;
        var near = state.UnitAt(new Tile(Barbarian.X, Barbarian.Y))!;
        var others = state.Units.Where(unit => unit.Army == near.Army && unit.Id != near.Id && unit.Character.Id == near.Character.Id)
            .Take(2).ToArray();
        var sigurd = state.Unit(0);
        Restart(state
            .With(sigurd with { Inventory = [.. sigurd.Inventory.Take(2), Weapon("Javelin")] })
            .With(others[0] with { Position = new Tile(Below.X, Below.Y) })
            .With(others[1] with { Position = new Tile(Far.X, Far.Y) }));
    }

    private static InventoryItem Weapon(string name) =>
        new(GameData.Load(DataFolder).Items.Single(item => item.EnglishName == name), 50, Kills: 0, Number: 1);
}
