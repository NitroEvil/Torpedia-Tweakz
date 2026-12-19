using System.Runtime.CompilerServices;
using HarmonyLib;
using Torpedia;
using Torpedia.Util;

namespace TorpediaTweakz;

/// <summary>
/// A sailor on a stow order gathers the other ordered items within a short walk before heading to storage: more
/// of the held kind into the hand stack, and anything else into their belt and backpack. The packed items are
/// then stowed one after another, each where the game would put it.
/// </summary>
internal static class StowSweep
{
    /// <summary>
    /// How far a sailor goes for another item: the game's own gather reach, counted in the path finder's cost,
    /// where a level step is 1.
    /// </summary>
    private static float Reach => LogisticsSettingsDef.Current.GatherReach;

    // The path search only keeps steps strictly under its cap, so a walk of exactly the reach needs a little slack.
    private const float _capSlack = 0.01f;

    // The widest search off the vessel, whose window of cells must fit the game's path search buffers.
    private const float _worldCap = 100f;

    /// <summary>The player's mod setting. Off leaves stow orders to the game.</summary>
    internal static TorpediaML.ModSetting<bool>? Enabled;

    private static bool Off => Enabled is { Value: false };

    private sealed class Load
    {
        public readonly List<Item> Packed = [];

        // Items the packs would not take after all, so the same task does not walk back to them.
        public readonly HashSet<Item> Refused = [];
    }

    private static readonly ConditionalWeakTable<StowTask, Load> _loads = new();

    private delegate NavSearchResult WorldSearch(NavSearchBuffers buffers, ref WorldNav nav, in NavQuery query);

    private static readonly WorldSearch _searchWorld = AccessTools.MethodDelegate<WorldSearch>(
        AccessTools.Method(typeof(NavSearchBuffers), "Search").MakeGenericMethod(typeof(WorldNav)));

    private static readonly Action<StowTask> _releasePile =
        AccessTools.MethodDelegate<Action<StowTask>>(AccessTools.Method(typeof(StowTask), "ReleasePile"));

    private static readonly Action<StowTask> _absorb =
        AccessTools.MethodDelegate<Action<StowTask>>(AccessTools.Method(typeof(StowTask), "Absorb"));

    private static readonly AccessTools.FieldRef<StowTask, Item?> _pile = AccessTools.FieldRefAccess<StowTask, Item?>("_pile");

    private static readonly AccessTools.FieldRef<StowTask, StowTask?> _gatheredBy =
        AccessTools.FieldRefAccess<StowTask, StowTask?>("GatheredBy");

    private static readonly AccessTools.FieldRef<StowTask, bool> _picksStorage =
        AccessTools.FieldRefAccess<StowTask, bool>("_picksStorage");

    private static readonly List<Item> _found = [];
    private static readonly List<float> _fromStorage = [];

    /// <summary>
    /// Index of the candidate farthest from storage that is worth the walk, or -1. A walk is worth it within the
    /// reach, and beyond it while the item is nearer to the sailor than to storage, since fetching it later from
    /// storage would be the longer way. Taking the far ones first and working back means none is left behind. A
    /// candidate that cannot beat the best so far is not walked. A negative walk means no route.
    /// </summary>
    internal static int Farthest(IReadOnlyList<float> fromStorage, Func<int, float> walk, float reach)
    {
        int best = -1;
        for (int i = 0; i < fromStorage.Count; i++)
        {
            if (best >= 0 && fromStorage[i] <= fromStorage[best])
            {
                continue;
            }
            float walked = walk(i);
            if (walked >= 0f && walked <= MathF.Max(reach, fromStorage[i]))
            {
                best = i;
            }
        }
        return best;
    }

    /// <summary>The game's own gather search for a stow order, with the reach measured as a walk. False leaves it to the game.</summary>
    internal static bool NextOfKind(GridBase vessel, KeyHash def, Human crew, GatherKind kind, out Item? found)
    {
        found = null;
        if (kind != GatherKind.Stow || Off)
        {
            return false;
        }
        found = Next(vessel, crew, item => item.DefHash == def);
        return true;
    }

    /// <summary>A loose item in this space with a stow order no sailor has taken, as the game's gather wants it.</summary>
    private static bool Ordered(Item item, IGridSpace space) =>
        item && !item.IsDestroying && item.StoredParent is null && item.Task is StowTask { IsOpenStowOrder: true }
        && !item.HeldByAgent && item.CanCollect && !item.MissionThing && item.SpaceOf() == space;

    /// <summary>The cost of the route between two cells of a space, in level steps, or negative when it is over the cap.</summary>
    private static float Walk(IGridSpace space, Human crew, LocalGridCoord from, LocalGridCoord to, float cap)
    {
        if (space is GridBase vessel)
        {
            return vessel.GetPathDistance(from, to, cap + _capSlack, PathSolving.MaxSearchNodes);
        }
        cap = MathF.Min(cap, _worldCap);
        WorldNav nav = WorldNav.Around(from, (int)MathF.Ceiling(cap), crew.AllowedCells);
        Span<Grid2> goal = [to];
        NavQuery query = new()
        {
            Start = from,
            Goals = goal,
            NodeBudget = PathSolving.MaxSearchNodes,
            StopAtFirstGoal = true,
            MaxCost = (cap + _capSlack) * nav.CheapestStep,
        };
        NavSearchResult result = _searchWorld(NavMainThread.Buffers, ref nav, in query);
        return result.Status == NavStatus.Found ? result.Cost / nav.CheapestStep : -1f;
    }

    private static Item? Next(IGridSpace space, Human crew, Predicate<Item> wanted)
    {
        LocalGridCoord from = space.AsLocalPosition(crew.WorldPosition);
        _found.Clear();
        _fromStorage.Clear();
        // With no storage chosen yet, the nearest item ranks first.
        IStorage? storage = (crew.Task as StowTask)?.Storage;
        ReadOnlySpan<int> slots = Items.DensePool.ActiveSlots;
        for (int i = 0; i < slots.Length; i++)
        {
            Item item = Items.DensePool.AtSlot(slots[i]);
            if (!Ordered(item, space) || !wanted(item))
            {
                continue;
            }
            float straight = Grid2.Distance(from, Cell(space, item));
            float fromStorage = storage is null ? -straight : Apart(storage.WorldPosition, item.WorldPosition);
            if (straight <= MathF.Max(Reach, fromStorage) && (crew.Tether is null || TetherRules.CanReach(crew, item.WorldPosition)))
            {
                _found.Add(item);
                _fromStorage.Add(fromStorage);
            }
        }
        int best = Farthest(_fromStorage, i => Walk(space, crew, from, Cell(space, _found[i]), MathF.Max(Reach, _fromStorage[i])), Reach);
        Item? next = best < 0 ? null : _found[best];
        _found.Clear();
        return next;
    }

    private static float Apart(Brutal.Numerics.float2 a, Brutal.Numerics.float2 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static LocalGridCoord Cell(IGridSpace space, Item item) =>
        space is GridBase ? item.LocalGridCoord : space.AsLocalPosition(item.WorldPosition);

    /// <summary>More of the held kind, off the vessel, where the game's own gather does not look.</summary>
    private static bool MergesInHand(Human agent, Item item) =>
        agent.CarriedItem is Stackable { HasFreeSpace: true } held && held.DefHash == item.DefHash;

    /// <summary>
    /// With nothing more for the hand on the vessel, aims the task at the next ordered item a pack would take, or
    /// in the water one the hand stack takes, marked as the game marks a pile it gathers.
    /// </summary>
    internal static bool AimAtOther(StowTask task)
    {
        Human agent = task.Agent;
        if (Off || agent is null || !_picksStorage(task) || !ReferenceEquals(agent.CarriedItem, task.Item))
        {
            return false;
        }
        IGridSpace space = agent.SpaceOf();
        _loads.TryGetValue(task, out Load? load);
        Item? item = Next(space, agent, found =>
            (space is not GridBase && MergesInHand(agent, found))
            || (load?.Refused.Contains(found) != true && BeltSlot.AnyPackTakes(agent, found)));
        if (item?.Task is not StowTask order)
        {
            return false;
        }
        _pile(task) = item;
        _gatheredBy(order) = task;
        return true;
    }

    /// <summary>
    /// On reaching a pile the hand cannot merge, ends that pile's own order and puts it in a pack, to stow once
    /// the held item is. False leaves the pile to the game.
    /// </summary>
    internal static bool TakeIntoPack(StowTask task)
    {
        Human agent = task.Agent;
        Item? pile = _pile(task);
        if (Off || agent is null || pile is null || !pile || pile.IsDestroying
            || pile.Task is not StowTask order || ReferenceEquals(order, task)
            || (agent.CarriedItem is Stackable { HasFreeSpace: true } held && held.DefHash == pile.DefHash))
        {
            return false;
        }
        _releasePile(task);
        _absorb(order);
        Load load = _loads.GetOrCreateValue(task);
        if (agent.StoreInPouch(pile))
        {
            load.Packed.Add(pile);
        }
        else
        {
            load.Refused.Add(pile);
            pile.TryStow();
        }
        return true;
    }

    /// <summary>
    /// After a task ends. Finished: the sailor takes the next packed item in hand and stows it, carrying the rest
    /// along. Otherwise the packed items are put down, and ordered stowed again unless the player stopped it.
    /// </summary>
    internal static void AfterClear(StowTask task, Human? agent, bool finished)
    {
        if (!_loads.TryGetValue(task, out Load? load))
        {
            return;
        }
        _loads.Remove(task);
        if (agent is null || !agent || agent.IsDestroying || agent.IsDead || !finished)
        {
            PutDown(load, agent, !task.StoppedByPlayer);
            return;
        }
        while (load.Packed.Count > 0)
        {
            Item next = load.Packed[0];
            load.Packed.RemoveAt(0);
            if (!InPackOf(agent, next))
            {
                continue;
            }
            if (agent.MoveToHand(next) == ActionResult.Success)
            {
                load.Refused.Clear();
                _loads.Add(StowTask.Create(next, agent), load);
                return;
            }
            Drop(next, reorder: true);
        }
    }

    /// <summary>Before a task lets go of its sailor to wait for another: the packed items do not leave with them.</summary>
    internal static void BeforeRelease(StowTask task)
    {
        if (_loads.TryGetValue(task, out Load? load))
        {
            _loads.Remove(task);
            PutDown(load, task.Agent, reorder: true);
        }
    }

    private static void PutDown(Load load, Human? agent, bool reorder)
    {
        // While a level is torn down the items stay packed, as nothing can be dropped or ordered then.
        if (agent is null || GameManager.GameState is not (GameState.Running or GameState.Paused or GameState.Event))
        {
            return;
        }
        foreach (Item item in load.Packed)
        {
            if (InPackOf(agent, item))
            {
                Drop(item, reorder);
            }
        }
    }

    private static void Drop(Item item, bool reorder)
    {
        item.StoredParent.DropFromStorage(item);
        if (reorder)
        {
            item.TryStow();
        }
    }

    private static bool InPackOf(Human agent, Item item) =>
        item && !item.IsDestroying && item.StoredParent is PortableChest pack && ReferenceEquals(pack.StoredParent, agent);
}
