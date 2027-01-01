using Fe4.Core.Data;
using Fe4.Core.Rules;

namespace Fe4.Game.Play;

/// <summary>The list of the player's units, which opens from the map's menu.</summary>
public partial class BattleControl
{
    internal static bool IsWide = true;

    // As it was the last time, so that it opens in the same way.
    private UnitList? _lastList;
    private int _lastPage;

    private void OpenUnits(Action goBack, int row = 0)
    {
        CloseWindows();
        _lastList = _session.ListUnits(_lastList);
        _list = new UnitListScreen(
            _lastList,
            _map.Units,
            IconData.Load(System.IO.Path.Combine(_portraits, "..", "icons")),
            id => Names.Of(_session.CharacterOf(id)),
            IsWide,
            _lastPage,
            row,
            sort => _list!.Use(_lastList = _session.Sort(_lastList, sort)),
            GoToUnit,
            id =>
            {
                var from = _list!.Row;
                _lastPage = _list.PageNow;
                OpenSheet(id, () => OpenUnits(goBack, from));
            },
            CloseList);
        _map.Interface.AddChild(_list);
        Enter(BattleStep.Units, _list.GoBack);

        void CloseList()
        {
            this.Sound("cancel");
            _lastPage = _list!.PageNow;
            goBack();
        }
    }

    private void GoToUnit(int id)
    {
        this.Sound("confirm");
        _lastPage = _list!.PageNow;
        if (State.Unit(id).InsideCastle is not null)
        {
            OpenCastle(id);
            return;
        }

        Release();
        _map.Camera.ReleaseMouse();
        _map.Cursor.PlaceAt(VectorOf(State.Unit(id).Position));
    }

    private void MoveInUnits(int x, int y, int jump)
    {
        if (x != 0 || y != 0)
        {
            _list!.Move(x, y);
        }
    }
}
