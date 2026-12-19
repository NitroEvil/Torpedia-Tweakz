using HarmonyLib;
using Torpedia;
using Torpedia.App;
using Torpedia.ModSystem;

namespace TorpediaTweakz;

/// <summary>
/// A Belt slot beside the game's one pack slot, so a sailor wears a mining belt and a backpack together. The
/// game's code reads a single pack through <see cref="Human.Pouch"/>; that stays the backpack, and a caller that
/// needs the belt sets <see cref="Viewing"/> for the length of the call.
/// </summary>
internal static class BeltSlot
{
    private const string _slotId = "Tweakz.Belt";
    private const string _beltId = "MiningBelt";
    private const string _coalId = "Coal";

    /// <summary>The player's mod setting. Read when the game starts, since it moves the mining belt's slot.</summary>
    internal static TorpediaML.ModSetting<bool>? Enabled;

    private static SlotTypeDef? _slot;

    /// <summary>Whether the belt slot is in use this run. Fixed when the game builds its slot lists.</summary>
    internal static bool Active => _slot is not null;

    /// <summary>When set, <see cref="Human.Pouch"/> answers with this pack instead of the backpack.</summary>
    [ThreadStatic] internal static PortableChest? Viewing;
    [ThreadStatic] internal static bool IsViewing;

    /// <summary>Points the mining belt at the Belt slot, before the game sorts item defs into slots.</summary>
    internal static void MoveBeltDef()
    {
        if (Enabled is { Value: false } || SlotTypeDef.Find(_slotId) is not { } slot
            || !GameBoot.Defs.TryFind<ThingDef>(_beltId, out ThingDef? def) || def is not ItemDef belt)
        {
            return;
        }
        belt.SlotTypeRef = DataRef<SlotTypeDef>.Resolved(slot);
        _slot = slot;
    }

    internal static bool IsBelt(Item? item) => Active && item is PortableChest && item.SlotTypeDef == _slot!;

    internal static PortableChest? BeltOf(Human human) =>
        Active ? human.StoredItems.Find(IsBelt) as PortableChest : null;

    internal static Slot? SlotOf(Human human) => Active ? human.EntityStorageController.GetSlot(_slot!) : null;

    /// <summary>The backpack: the sailor's pack that is not in the Belt slot.</summary>
    internal static PortableChest? BackpackOf(Human human) =>
        human.StoredItems.Find(item => item is PortableChest && !IsBelt(item)) as PortableChest;

    /// <summary>Whether the belt or the backpack would take this item.</summary>
    internal static bool AnyPackTakes(Human human, Item item) =>
        human.Pouch?.CanTakeItem(item) == true || BeltOf(human)?.CanTakeItem(item) == true;

    /// <summary>
    /// Runs one of the game's pack methods against the belt, then, when that fails, against the backpack. The
    /// call re-enters its own patch while <see cref="IsViewing"/> is set, which then lets the game's code run.
    /// Returns false when there is no belt, to leave the call to the game.
    /// </summary>
    internal static bool BeltThenBackpack(Human human, Func<bool> call, out bool result)
    {
        result = false;
        if (IsViewing || BeltOf(human) is not { } belt)
        {
            return false;
        }
        IsViewing = true;
        try
        {
            result = FirstThatWorks(belt, BackpackOf(human), pack =>
            {
                Viewing = pack;
                return call();
            });
        }
        finally
        {
            Viewing = null;
            IsViewing = false;
        }
        return true;
    }

    /// <summary>Tries the first pack, and the second only when the first fails and there is one.</summary>
    internal static bool FirstThatWorks<T>(T first, T? second, Func<T, bool> attempt) where T : class =>
        attempt(first) || (second is not null && attempt(second));

    /// <summary>Points <see cref="Human.Pouch"/> at the belt while the game handles an item that is in it.</summary>
    internal static bool ViewBeltFor(Human human, Item? item)
    {
        if (IsViewing || item is null || BeltOf(human) is not { } belt || !ReferenceEquals(item.StoredParent, belt))
        {
            return false;
        }
        IsViewing = true;
        Viewing = belt;
        return true;
    }

    /// <summary>Points <see cref="Human.Pouch"/> at the backpack while the game draws the backpack's row.</summary>
    internal static bool ViewBackpackRow(Human crew)
    {
        if (IsViewing || !Active)
        {
            return false;
        }
        IsViewing = true;
        Viewing = BackpackOf(crew);
        return true;
    }

    /// <summary>The sailor's other pack, while a pack row is drawn, holds this item.</summary>
    internal static bool InOtherPack(Human human, Item item) =>
        IsViewing && item.StoredParent is PortableChest pack && !ReferenceEquals(pack, Viewing)
        && ReferenceEquals(pack.StoredParent, human);

    /// <summary>
    /// An item dropped on one pack row from the other leaves its old pack first, when the new one takes it. The
    /// game's store only adds, so the item would otherwise be listed in both.
    /// </summary>
    internal static void LeaveOtherPack(Human human, Item item)
    {
        if (InOtherPack(human, item) && Viewing is { } target && target.CanTakeItem(item))
        {
            item.StoredParent.DropFromStorage(item);
        }
    }

    internal static void EndView()
    {
        Viewing = null;
        IsViewing = false;
    }

    /// <summary>
    /// With the belt slot off, a loaded sailor wearing a mining belt and another pack drops the belt at their
    /// feet, contents and all, since both now want the one pack slot.
    /// </summary>
    internal static void DropSecondPack(Human human)
    {
        if (Active)
        {
            return;
        }
        List<PortableChest> packs = human.StoredItems.OfType<PortableChest>().ToList();
        if (packs.Count < 2 || packs.Find(pack => pack.DefId == _beltId) is not { } belt)
        {
            return;
        }
        human.DropFromStorage(belt);
        human.EntityStorageController.Add(packs.Find(pack => !ReferenceEquals(pack, belt))!);
    }

    /// <summary>A mining belt also registers coal, which is not ore.</summary>
    internal static void AddCoal(PortableChest chest)
    {
        if (Active && chest.DefId == _beltId && GameBoot.Defs.TryFind<ThingDef>(_coalId, out ThingDef? coal) && coal is ItemDef item)
        {
            chest.StorageController.Register(item);
        }
    }

    private static readonly Action<Human, float> _drawPouchRow =
        AccessTools.MethodDelegate<Action<Human, float>>(AccessTools.Method("Torpedia.Ui.CrewUi:DrawPouchRow"));

    private static readonly Action<EntityStorageController, Slot?> _setPouchSlot =
        AccessTools.MethodDelegate<Action<EntityStorageController, Slot?>>(
            AccessTools.PropertySetter(typeof(EntityStorageController), nameof(EntityStorageController.PouchSlot)));

    [ThreadStatic] private static bool _drawing;

    /// <summary>Draws the belt as a second pack row, by running the game's pack row against the Belt slot.</summary>
    internal static void DrawBeltRow(Human crew, float cell)
    {
        if (_drawing || SlotOf(crew) is not { } slot)
        {
            return;
        }
        EntityStorageController storage = crew.EntityStorageController;
        Slot? pouchSlot = storage.PouchSlot;
        _drawing = true;
        IsViewing = true;
        Viewing = BeltOf(crew);
        _setPouchSlot(storage, slot);
        Brutal.ImGuiApi.ImGui.PushID(0x7EB7);
        try
        {
            _drawPouchRow(crew, cell);
        }
        finally
        {
            Brutal.ImGuiApi.ImGui.PopID();
            _setPouchSlot(storage, pouchSlot);
            Viewing = null;
            IsViewing = false;
            _drawing = false;
        }
    }
}
