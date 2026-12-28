using Torpedia;

namespace TorpediaTweakz;

/// <summary>
/// Stow orders from the inventory menu, for an item in the selected sailor's belt or backpack and for the haul and
/// materials a pack holds. Both answer as the game's own menu entries do: what the entry looks like, and on a click, the order.
/// </summary>
internal static class PackMenu
{
    internal static readonly GameString StowContents = GameString.GetOrCreate("Tweakz.StowContents", "Stow contents");

    /// <summary>The Stow entry of an item in a pack, which the game greys out as already put away. Null leaves it to the game.</summary>
    internal static InteractionResult? StowItem(Item item, bool order)
    {
        Human human = CursorManager.Instance.SelectedHuman;
        if (!human || human.IsDead || !item.Stowable || item.Task is not null || !StowSweep.InPackOf(human, item))
        {
            return null;
        }
        if (!StowSweep.KeepsHeld(human, (PortableChest)item.StoredParent))
        {
            return InteractionResult.Disabled(DisabledReasonKind.CrewCannotCarry, human);
        }
        if (order)
        {
            StowSweep.StowFromPack(human, item);
        }
        return InteractionResult.Enabled;
    }

    /// <summary>
    /// The entry of a worn pack that stows the haul and materials in it. The materials become haul, so what is left
    /// when the sailor is called away is still stowed later.
    /// </summary>
    internal static InteractionResult StowAll(PortableChest pack, bool order)
    {
        Human human = CursorManager.Instance.SelectedHuman;
        if (StowSweep.Off || !human || human.IsDead || !pack.IsWorn || !ReferenceEquals(pack.StoredParent, human))
        {
            return InteractionResult.Hide;
        }
        if (pack.StoredItems.Count == 0)
        {
            return InteractionResult.Disabled(DisabledReasonKind.StorageEmpty, pack);
        }
        if (pack.StoredItems.Find(item => IsCargo(item) && item.Task is null && StowTask.FindStorageFor(item) is not null) is not { } first)
        {
            return InteractionResult.DisabledSilently;
        }
        if (!StowSweep.KeepsHeld(human, pack))
        {
            return InteractionResult.Disabled(DisabledReasonKind.CrewCannotCarry, human);
        }
        if (order)
        {
            foreach (Item item in pack.StoredItems)
            {
                item.WorkHaul = IsCargo(item);
            }
            StowSweep.StowFromPack(human, first);
        }
        return InteractionResult.Enabled;
    }

    /// <summary>Harvest, salvage and raw materials. The rest is the sailor's own kit: tools, food, bandages, ammunition and repair kits.</summary>
    private static bool IsCargo(Item item) =>
        item.Stowable && (item.WorkHaul || item is Resource and not (Food or AmmunitionBase or RepairKit));
}
