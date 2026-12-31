using System.Runtime.CompilerServices;
using HarmonyLib;
using Torpedia;
using Torpedia.Tasks;
using Torpedia.Util;

namespace TorpediaTweakz;

/// <summary>
/// A sailor on a stow order gathers the other ordered items within a short walk before heading to storage: more
/// of the held kind into the hand stack, and anything else into their belt and backpack. The packed items are
/// then stowed one after another, each where the game would put it, followed by the haul the packs already held.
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

    internal static bool Off => Enabled is { Value: false };

    /// <summary>The player's mod settings for what crew keep in their packs. Off makes that kind cargo.</summary>
    internal static TorpediaML.ModSetting<bool>? KeepFood;
    internal static TorpediaML.ModSetting<bool>? KeepMedical;
    internal static TorpediaML.ModSetting<bool>? KeepSupplies;

    /// <summary>Whether a stowable item in a pack is put away: haul always, anything else unless the sailor keeps it.</summary>
    internal static bool Cargo(bool stowable, bool haul, bool kept) => stowable && (haul || !kept);

    /// <summary>
    /// Whether an item in a pack is cargo, to be put away, rather than the sailor's own. Harvest, salvage and what
    /// a stow order gathered always are. Raw materials are too, and food, medicine, ammunition and repair kits
    /// when the player has crew not keep them. The rest is kept: tools, weapons, diving gear and mission items.
    /// </summary>
    internal static bool IsCargo(Item item) => Cargo(item.Stowable && !item.MissionThing, item.WorkHaul, Kept(item));

    private static bool Kept(Item item) => item switch
    {
        Food => KeepFood is not { Value: false },
        AmmunitionBase or RepairKit => KeepSupplies is not { Value: false },
        Resource => false,
        _ => !Items.IsHealing(item) || KeepMedical is not { Value: false },
    };

    /// <summary>Whether the pack holds a stack the sailor keeps that this item would join, and so be kept with it.</summary>
    private static bool JoinsKept(PortableChest? pack, Item item) =>
        pack?.StoredItems.Exists(stored => !IsCargo(stored) && stored.CanMerge(item)) == true;

    private sealed class Load
    {
        public readonly List<Item> Packed = [];

        // Items the packs would not take after all, so the same task does not walk back to them.
        public readonly HashSet<Item> Refused = [];

        // In the water, the centre of the collection box being cleared.
        public LocalGridCoord? Anchor;
    }

    // In the water, items are gathered a 5x5 box at a time: this many cells either side of the anchor.
    private const int _boxRadius = 2;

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

    private delegate PathTaskBase<Human>? BestJob(Human human, out int rank, out float steps);

    // The job the game would hand this sailor next.
    private static readonly BestJob _bestJob = AccessTools.MethodDelegate<BestJob>(AccessTools.Method(typeof(WorkChoice), "Best"));

    // While the game runs its tasks the waiting jobs are only partly listed, so nobody can be told to be out of work.
    private static readonly AccessTools.FieldRef<bool> _runningTasks =
        AccessTools.StaticFieldRefAccess<bool>(AccessTools.Field(typeof(Torpedia.Tasks.Tasks), "_iterating"));

    private static readonly List<Item> _found = [];
    private static readonly List<float> _metric = [];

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

    /// <summary>
    /// Index of the candidate with the shortest walk within the reach, or -1. The straight line is never longer
    /// than the walk, so a candidate whose straight line cannot beat the best walk so far is not walked. A
    /// negative walk means no route.
    /// </summary>
    internal static int Nearest(IReadOnlyList<float> straight, Func<int, float> walk, float reach)
    {
        int best = -1;
        float bestWalk = reach;
        for (int i = 0; i < straight.Count; i++)
        {
            if (best >= 0 ? straight[i] >= bestWalk : straight[i] > reach)
            {
                continue;
            }
            float walked = walk(i);
            if (walked >= 0f && (best >= 0 ? walked < bestWalk : walked <= reach))
            {
                best = i;
                bestWalk = walked;
            }
        }
        return best;
    }

    /// <summary>Whether a cell lies in the 5x5 collection box around the anchor.</summary>
    internal static bool InBox(LocalGridCoord anchor, LocalGridCoord cell) =>
        Math.Abs(cell.X - anchor.X) <= _boxRadius && Math.Abs(cell.Y - anchor.Y) <= _boxRadius;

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

    /// <summary>
    /// A loose item reached from this space with a stow order no sailor has taken, as the game's gather wants it.
    /// </summary>
    private static bool Ordered(Item item, IGridSpace space, Human crew) =>
        item && !item.IsDestroying && item.StoredParent is null && item.Task is StowTask { IsOpenStowOrder: true }
        && !item.HeldByAgent && item.CanCollect && !item.MissionThing && ReachOf(item, crew).GridSpace == space;

    /// <summary>
    /// Where the game sends a sailor to take the item. An item floating against a hull belongs to the vessel but
    /// is reached from a water cell of the world, and one at the surface from the cell below it.
    /// </summary>
    private static SpacialGrid ReachOf(Item item, Human crew) => new(item, crew);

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

    /// <summary>Fills the found list with the ordered items of this space that are wanted and inside the sailor's tether.</summary>
    private static void Collect(IGridSpace space, Human crew, Predicate<Item> wanted)
    {
        _found.Clear();
        ReadOnlySpan<int> slots = Items.DensePool.ActiveSlots;
        for (int i = 0; i < slots.Length; i++)
        {
            Item item = Items.DensePool.AtSlot(slots[i]);
            if (Ordered(item, space, crew) && wanted(item) && (crew.Tether is null || TetherRules.CanReach(crew, item.WorldPosition)))
            {
                _found.Add(item);
            }
        }
    }

    private static Item? Next(IGridSpace space, Human crew, Predicate<Item> wanted)
    {
        LocalGridCoord from = space.AsLocalPosition(crew.WorldPosition);
        // With no storage chosen yet, the nearest item ranks first.
        IStorage? storage = (crew.Task as StowTask)?.Storage;
        float FromStorage(Item item) =>
            storage is null ? -Grid2.Distance(from, Cell(crew, item)) : Apart(storage.WorldPosition, item.WorldPosition);
        Collect(space, crew, item => wanted(item) && Grid2.Distance(from, Cell(crew, item)) <= MathF.Max(Reach, FromStorage(item)));
        _metric.Clear();
        foreach (Item item in _found)
        {
            _metric.Add(FromStorage(item));
        }
        int best = Farthest(_metric, i => Walk(space, crew, from, Cell(crew, _found[i]), MathF.Max(Reach, _metric[i])), Reach);
        Item? next = best < 0 ? null : _found[best];
        _found.Clear();
        return next;
    }

    /// <summary>
    /// In the water: the nearest wanted item in the collection box, which starts around the first item picked up.
    /// With the box cleared, the nearest wanted item within the reach, which becomes the next box's anchor.
    /// </summary>
    private static Item? NextInWater(IGridSpace space, Human crew, Load load, Predicate<Item> wanted)
    {
        LocalGridCoord from = space.AsLocalPosition(crew.WorldPosition);
        LocalGridCoord anchor = load.Anchor ??= from;
        Item? next = NearestTo(space, crew, from, item => wanted(item) && InBox(anchor, Cell(crew, item)));
        if (next is null)
        {
            next = NearestTo(space, crew, from, wanted);
            if (next is not null)
            {
                load.Anchor = Cell(crew, next);
            }
        }
        return next;
    }

    private static Item? NearestTo(IGridSpace space, Human crew, LocalGridCoord from, Predicate<Item> wanted)
    {
        Collect(space, crew, wanted);
        _metric.Clear();
        foreach (Item item in _found)
        {
            _metric.Add(Grid2.Distance(from, Cell(crew, item)));
        }
        int best = Nearest(_metric, i => Walk(space, crew, from, Cell(crew, _found[i]), Reach), Reach);
        Item? next = best < 0 ? null : _found[best];
        _found.Clear();
        return next;
    }

    private static float Apart(Brutal.Numerics.float2 a, Brutal.Numerics.float2 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>The cell a sailor takes the item from, in the space <see cref="Ordered"/> matched it to.</summary>
    private static LocalGridCoord Cell(Human crew, Item item) => ReachOf(item, crew).LocalGridCoord;

    /// <summary>More of the held kind, off the vessel, where the game's own gather does not look.</summary>
    private static bool MergesInHand(Human agent, Item item) =>
        agent.CarriedItem is Stackable { HasFreeSpace: true } held && held.DefHash == item.DefHash;

    /// <summary>
    /// With nothing more for the hand on the vessel, aims the task at the next ordered item a pack would take, or
    /// in the water one the hand stack takes, marked as the game marks a pile it gathers. In the water the items
    /// are taken a 5x5 box at a time, nearest first.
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
        Predicate<Item> wanted = found =>
            (space is not GridBase && MergesInHand(agent, found))
            || (load?.Refused.Contains(found) != true && BeltSlot.AnyPackTakes(agent, found)
                && !JoinsKept(BeltSlot.BeltOf(agent), found) && !JoinsKept(BeltSlot.BackpackOf(agent), found));
        Item? item;
        if (space is GridBase)
        {
            item = Next(space, agent, wanted);
        }
        else
        {
            load ??= _loads.GetOrCreateValue(task);
            item = NextInWater(space, agent, load, wanted);
        }
        if (item?.Task is not StowTask order)
        {
            return false;
        }
        _pile(task) = item;
        _gatheredBy(order) = task;
        return true;
    }

    /// <summary>
    /// On reaching a pile the hand cannot merge, ends that pile's own order and puts it in a pack as haul, to stow
    /// once the held item is. False leaves the pile to the game.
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
        pile.WorkHaul = true;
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
    /// along, and after those the haul already in their packs. Otherwise the packed items are put down, and
    /// ordered stowed again unless the player stopped it.
    /// </summary>
    internal static void AfterClear(StowTask task, Human? agent, bool finished)
    {
        if (_loads.TryGetValue(task, out Load? load))
        {
            _loads.Remove(task);
        }
        if (agent is null || !agent || agent.IsDestroying || agent.IsDead || !finished)
        {
            if (load is not null)
            {
                PutDown(load, agent, !task.StoppedByPlayer);
            }
            return;
        }
        // A sailor the finished order sent back to an earlier job keeps their packs as they are.
        bool emptiesPacks = !Off && _picksStorage(task) && !agent.NonPlayableCharacter && agent.Task is null;
        while (true)
        {
            Item? next = NextPacked(agent, load);
            if (next is null && emptiesPacks)
            {
                next = NextHaul(agent);
            }
            if (next is null)
            {
                return;
            }
            if (TakeInHand(agent, next))
            {
                FillFoodSlot(agent);
                if (!ReferenceEquals(agent.CarriedItem, next))
                {
                    continue;
                }
                StowTask follow = StowTask.Create(next, agent);
                if (load is not null)
                {
                    load.Refused.Clear();
                    load.Anchor = null;
                    _loads.Add(follow, load);
                }
                return;
            }
            Drop(next, reorder: true);
        }
    }

    /// <summary>
    /// Takes an item from a pack into the hand. The game clears its haul mark on the way out, which is put back so
    /// that a sailor called away before stowing it still stows it once idle. The same goes for haul already in
    /// hand, which swaps into the pack.
    /// </summary>
    private static bool TakeInHand(Human agent, Item item)
    {
        bool haul = item.WorkHaul;
        Item? heldHaul = agent.CarriedItem is { WorkHaul: true } held ? held : null;
        if (agent.MoveToHand(item) != ActionResult.Success)
        {
            return false;
        }
        item.WorkHaul = haul;
        if (heldHaul is not null && InPackOf(agent, heldHaul))
        {
            heldHaul.WorkHaul = true;
        }
        return true;
    }

    /// <summary>Whether taking an item from this pack leaves the sailor a place for what they hold, so it is not dropped.</summary>
    internal static bool KeepsHeld(Human human, PortableChest pack) =>
        human.CarriedItem is not { } held || BeltSlot.AnyPackTakes(human, held) || pack.StorageController.IsEnabled(held.DefHash);

    /// <summary>
    /// The player's order to stow an item from a pack, in place of what the sailor is doing. What they hold goes
    /// into a pack first, or swaps places with the item.
    /// </summary>
    internal static void StowFromPack(Human human, Item item)
    {
        human.PlayerOverridePath();
        // Ending a stow order puts down what it had packed, which can be this item.
        if (!InPackOf(human, item) || !KeepsHeld(human, (PortableChest)item.StoredParent))
        {
            return;
        }
        if (human.CarriedItem is { } held)
        {
            human.StoreInPouch(held);
        }
        if (TakeInHand(human, item))
        {
            StowTask.Create(item, human);
        }
    }

    /// <summary>The next item this order put in a pack that is still there.</summary>
    private static Item? NextPacked(Human agent, Load? load)
    {
        while (load?.Packed.Count > 0)
        {
            Item next = load.Packed[0];
            load.Packed.RemoveAt(0);
            if (InPackOf(agent, next))
            {
                return next;
            }
        }
        return null;
    }

    /// <summary>The next cargo item in the sailor's packs that some storage would take.</summary>
    private static Item? NextHaul(Human agent) => Haul(BeltSlot.BackpackOf(agent)) ?? Haul(BeltSlot.BeltOf(agent));

    internal static Item? Haul(PortableChest? pack) =>
        pack?.StoredItems.Find(item => IsCargo(item) && !item.IsDestroying && item.Task is null
            && StowTask.FindStorageFor(item) is not null);

    /// <summary>Puts one of the fresh food a sailor holds in their Food slot when that slot is empty.</summary>
    private static void FillFoodSlot(Human human)
    {
        if (human.CarriedItem is Food { IsRancid: false, Task: null } food && food.SlotTypeDef != SlotTypeDef.None
            && human.EntityStorageController.GetOccupant(food.SlotTypeDef) is null
            && !human.GuestRefuses(Interaction.AddToFoodSlot))
        {
            human.AddToFoodSlot(food.Quantity > 1 && food.Split(1) is Food one ? one : food);
        }
    }

    /// <summary>
    /// An idle sailor aboard holding food fills their empty Food slot from it. What is left in the hand becomes
    /// haul when crew do not keep food, so the game has them stow it.
    /// </summary>
    internal static void SettleHeldFood(Human human)
    {
        if (Off || human.NonPlayableCharacter || human.Task is not null || human.Parent != GameManager.PlayerGridBase
            || human.CarriedItem is not Food { Task: null })
        {
            return;
        }
        FillFoodSlot(human);
        if (human.CarriedItem is Food left && IsCargo(left))
        {
            left.WorkHaul = true;
        }
    }

    /// <summary>
    /// An idle sailor aboard with no haul in hand starts stowing the cargo in their packs. What they hold goes into
    /// a pack first, and when none can take it the cargo stays put. A sailor is also idle for a moment between two
    /// jobs, so one with a job waiting keeps their packs for it. Returns whether a stow was started.
    /// </summary>
    internal static bool StowPackHaul(Human human)
    {
        if (Off || human.NonPlayableCharacter || human.Task is not null || human.Parent != GameManager.PlayerGridBase
            || _runningTasks() || NextHaul(human) is not { StoredParent: PortableChest pack } next
            || _bestJob(human, out _, out _) is not null)
        {
            return false;
        }
        // Moving the haul to the hand swaps the two, so a full pack still has room for a held item of a kind it takes.
        if (human.CarriedItem is { } held
            && (held.Task is not null || (!human.StashCarriedInPouch() && !pack.StorageController.IsEnabled(held.DefHash))))
        {
            return false;
        }
        if (!TakeInHand(human, next))
        {
            return false;
        }
        FillFoodSlot(human);
        if (ReferenceEquals(human.CarriedItem, next))
        {
            StowTask.Create(next, human);
        }
        return true;
    }

    /// <summary>
    /// A sailor who finishes a piece of salvage with no room left stows their haul before the next piece, as the
    /// game has one do after harvesting. Otherwise what they cannot carry is left at the wreck.
    /// </summary>
    internal static void AfterSalvage(SalvageTask task)
    {
        Human agent = task.Agent;
        if (Off || agent is null || agent.NonPlayableCharacter || agent.Drafted || agent.CarriedItem is not { WorkHaul: true } held
            || agent.StashCarriedInPouch() || (held is Stackable { HasFreeSpace: true } && NextHaul(agent) is null))
        {
            return;
        }
        task.ReleaseAgent();
        agent.StowWorkHaul();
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

    internal static bool InPackOf(Human agent, Item item) =>
        item && !item.IsDestroying && item.StoredParent is PortableChest pack && ReferenceEquals(pack.StoredParent, agent);
}
