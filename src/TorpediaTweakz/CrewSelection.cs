using Brutal.ImGuiApi;
using Brutal.Numerics;
using HarmonyLib;
using Torpedia;
using Torpedia.App;
using Torpedia.InputSystem;
using Torpedia.Ui;
using Torpedia.Util;

namespace TorpediaTweakz;

/// <summary>
/// Box selection of crew into the game's own selection group, and right-click on open ground as a direct
/// move order for a selection made only of crew.
/// </summary>
internal static class CrewSelection
{
    private const float _dragPixels = 8f;

    private static readonly AccessTools.FieldRef<CursorManager, List<Thing>> _group =
        AccessTools.FieldRefAccess<CursorManager, List<Thing>>("_group");
    private static float2? _dragStart;
    private static readonly List<Human> _ordered = [];

    internal static bool IsDrag(float dx, float dy) => dx * dx + dy * dy >= _dragPixels * _dragPixels;

    /// <summary>Whether the point lies in the rectangle spanned by two opposite corners, given in any order.</summary>
    internal static bool Contains(float ax, float ay, float bx, float by, float px, float py) =>
        px >= MathF.Min(ax, bx) && px <= MathF.Max(ax, bx) && py >= MathF.Min(ay, by) && py <= MathF.Max(ay, by);

    /// <summary>Horizontal cell offset of the nth group member from the clicked cell: 0, 1, -1, 2, -2 and so on.</summary>
    internal static int Offset(int index) => index % 2 == 1 ? (index + 1) / 2 : -(index / 2);

    /// <summary>The mouse in ImGui screen space, top-left origin. The game's own mouse position counts up from the bottom.</summary>
    private static float2 Mouse() => new(InputController.MousePosition.X, Screen.Height - InputController.MousePosition.Y);

    internal static void Update()
    {
        float2 mouse = Mouse();
        if (Controls.MousePrimary.WasPressedThisFrame)
        {
            _dragStart = CanSelect() ? mouse : null;
        }
        if (_dragStart is not { } start || Controls.MousePrimary.IsDown)
        {
            return;
        }
        _dragStart = null;
        if (IsDrag(mouse.X - start.X, mouse.Y - start.Y))
        {
            SelectInside(start, mouse);
        }
    }

    internal static void Draw()
    {
        if (CursorManager.Instance is { } cursor)
        {
            GroupPathLines.Draw(Group(cursor));
        }
        float2 mouse = Mouse();
        if (_dragStart is not { } start || !IsDrag(mouse.X - start.X, mouse.Y - start.Y))
        {
            return;
        }
        float2 min = new(MathF.Min(start.X, mouse.X), MathF.Min(start.Y, mouse.Y));
        float2 max = new(MathF.Max(start.X, mouse.X), MathF.Max(start.Y, mouse.Y));
        ImGui.GetForegroundDrawList().AddRect(in min, in max, Colors.White, 0f, ImDrawFlags.None, 1f);
    }

    /// <summary>
    /// Keeps the crew group across a right-click on something outside it. The game empties the group before
    /// it opens that thing's menu, so its rows could otherwise only act on a single selected sailor.
    /// </summary>
    internal static void RememberGroup(CursorManager cursor, Thing target)
    {
        _ordered.Clear();
        List<Thing> group = Group(cursor);
        if (target && !group.Contains(target) && group.TrueForAll(IsPlayerCrew))
        {
            _ordered.AddRange(group.ConvertAll(thing => (Human)thing));
        }
    }

    /// <summary>Sends every remembered group member to attack. False when no group was remembered.</summary>
    internal static bool AttackWithGroup(Creature creature)
    {
        if (_ordered.Count == 0)
        {
            return false;
        }
        foreach (Human human in _ordered)
        {
            if (!IsPlayerCrew(human) || !human.WakeForOrder())
            {
                continue;
            }
            if (LoadedWeapon.OperatedBy(human) is { } weapon)
            {
                weapon.OrderAttack(creature);
            }
            else
            {
                AttackTask.Create(creature, human);
            }
        }
        return true;
    }

    /// <summary>Orders a crew-only selection to the right-clicked spot. False leaves the click to the game's menu.</summary>
    internal static bool MoveToClick(CursorManager cursor)
    {
        if (ShipEditor.MovingStructure)
        {
            return false;
        }
        LocalGridCoord clicked = CursorManager.LocalMouseGrid;
        // Open water is passed as no grid space, as the game's own Move row does.
        GridBase space = (CursorManager.MouseGridSpace as GridBase)!;
        List<Thing> group = Group(cursor);
        if (group.Count == 0)
        {
            Human human = cursor.SelectedHuman;
            // A right-click on the sailor's own cell stays theirs, so their menu remains reachable.
            if (!IsPlayerCrew(human) || WorldPosition.Distance(human.WorldPosition, CursorManager.CursorWorldPosition) < 1f)
            {
                return false;
            }
            human.MoveToMousePosition(clicked, space);
            return true;
        }
        if (!group.TrueForAll(IsPlayerCrew))
        {
            return false;
        }
        for (int i = 0; i < group.Count; i++)
        {
            int x = clicked.X + Offset(i);
            int y = clicked.Y;
            ((Human)group[i]).MoveToMousePosition(new LocalGridCoord(in x, in y), space);
        }
        return true;
    }

    private static bool IsPlayerCrew(Thing thing) => thing is Human { IsDead: false, NonPlayableCharacter: false } && thing;

    private static bool CanSelect() =>
        !PauseMenu.ShowPauseMenu && CursorManager.CanUseCursor && Cursor.AllowMouseInput && GameManager.PlayerGridBase
        && ShipEditor.Instance.EditorMode is EditorMode.None or EditorMode.Select;

    private static void SelectInside(float2 start, float2 end)
    {
        GridBase vessel = GameManager.PlayerGridBase;
        if (!vessel)
        {
            return;
        }
        // shortcut: uses the untilted world position, so the box is slightly off on a heavily listing vessel.
        // Apply VesselTilt.ToDrawn if that shows.
        List<Human> hits = vessel.Crew.FindAll(human =>
        {
            if (!IsPlayerCrew(human) || human.IsInFogOfWar())
            {
                return false;
            }
            float2 screen = WorldDraw.WorldToScreen(human.WorldPosition);
            return Contains(start.X, start.Y, end.X, end.Y, screen.X, screen.Y);
        });
        if (hits.Count == 0)
        {
            return;
        }
        CursorManager cursor = CursorManager.Instance;
        cursor.ClearSelectedThing();
        if (hits.Count == 1)
        {
            cursor.SelectedHuman = hits[0];
            // A box selects without opening the sailor's inventory, which a plain click does.
            SelectableThings.ShowEntityInfo = false;
            return;
        }
        Group(cursor).AddRange(hits);
    }

    private static List<Thing> Group(CursorManager cursor) => _group(cursor);
}
