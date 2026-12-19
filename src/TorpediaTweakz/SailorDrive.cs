using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.InputSystem;
using Torpedia.Tasks;

namespace TorpediaTweakz;

/// <summary>Moves the one selected, drafted sailor with the game's move keys, which otherwise steer the submarine.</summary>
internal static class SailorDrive
{
    // shortcut: a held key re-orders a move this many cells ahead each time the resolved cell changes, so the
    // sailor re-paths about once a cell. Replace with direct steering if that stutters.
    private const int _reach = 3;

    /// <summary>The player's mod setting for this feature. Off hands the move keys back to the submarine.</summary>
    internal static TorpediaML.ModSetting<bool>? Enabled;

    private static Action<Human, GridBase?, Grid2, bool>? _orderMove;
    private static Human? _driven;
    private static GridBase? _vessel;
    private static Grid2 _cell;

    /// <summary>Grid direction of the held move keys, with up as positive Y. Opposing keys cancel.</summary>
    internal static (int X, int Y) Direction(bool up, bool down, bool left, bool right) =>
        ((right ? 1 : 0) - (left ? 1 : 0), (up ? 1 : 0) - (down ? 1 : 0));

    internal static bool Drives(bool drafted, bool playerControlled, int groupCount, bool operating) =>
        drafted && playerControlled && groupCount == 0 && !operating;

    /// <summary>The sailor the move keys belong to, or null when they belong to the submarine.</summary>
    internal static Human? Target()
    {
        if (Enabled is { Value: false })
        {
            return null;
        }
        CursorManager cursor = CursorManager.Instance;
        Human human = cursor.SelectedHuman;
        if (!human)
        {
            return null;
        }
        bool operating = human.Task is OperateTask || ReferenceEquals(GameManager.PlayerSubmarine?.Helm?.Operator, human);
        return Drives(human.Drafted, human.IsPlayerControlled, cursor.GroupCount, operating) ? human : null;
    }

    internal static void Drive()
    {
        Human? human = PauseMenu.ShowPauseMenu ? null : Target();
        (int x, int y) = human is null
            ? (0, 0)
            : Direction(Controls.MoveUp.IsDown, Controls.MoveDown.IsDown, Controls.MoveLeft.IsDown, Controls.MoveRight.IsDown);
        if (x == 0 && y == 0)
        {
            if (_driven is { } stopped && stopped && stopped.Drafted)
            {
                Order(stopped, 0, 0);
            }
            _driven = null;
            return;
        }
        if (!ReferenceEquals(human, _driven))
        {
            _driven = human;
            _vessel = null;
            _cell = new Grid2(int.MinValue, int.MinValue);
        }
        Order(human!, x, y);
    }

    private static void Order(Human human, int x, int y)
    {
        WorldPosition goal = human.WorldPosition + new float2(x, y) * _reach;
        IGridSpace found = GridBase.Get(goal);
        LocalGridCoord clicked = found.AsLocalPosition(goal);
        // The game passes open water as no grid space, which is what keeps a goal from rising above the surface.
        GridBase space = (found as GridBase)!;
        if (MoveClick.IsLockedDoor(clicked, space))
        {
            return;
        }
        MoveClick.ResolveClick(clicked, space, goal, human.AllowedCells, out GridBase vessel, out Grid2 cell);
        if (ReferenceEquals(vessel, _vessel) && cell == _cell)
        {
            return;
        }
        _vessel = vessel;
        _cell = cell;
        _orderMove ??= AccessTools.MethodDelegate<Action<Human, GridBase?, Grid2, bool>>(AccessTools.Method(typeof(Human), "OrderMove"));
        _orderMove(human, vessel, cell, false);
    }
}
