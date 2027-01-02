using Torpedia;

namespace TorpediaTweakz;

/// <summary>
/// Stow orders from the inventory menu, for an item in the selected sailor's belt or backpack and for the cargo
/// a pack holds. Both answer as the game's own menu entries do: what the entry looks like, and on a click, the order.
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

    /// <summary>The entry of a worn pack that stows the cargo in it, as <see cref="StowSweep.IsCargo"/> tells it.</summary>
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
        if (StowSweep.Haul(pack) is not { } first)
        {
            return InteractionResult.DisabledSilently;
        }
        if (!StowSweep.KeepsHeld(human, pack))
        {
            return InteractionResult.Disabled(DisabledReasonKind.CrewCannotCarry, human);
        }
        if (order)
        {
            StowSweep.StowFromPack(human, first);
        }
        return InteractionResult.Enabled;
    }
}
