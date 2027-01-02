using HarmonyLib;
using Torpedia;
using Torpedia.Tasks;

namespace TorpediaTweakz;

/// <summary>
/// A reactor or lantern running out of fuel asks for a delivery by itself, on any base in the level, and the game
/// offers that work to the player's crew wherever they are. They do not volunteer for it. A delivery the
/// player ordered is still theirs to take.
/// </summary>
internal static class ForeignSupply
{
    private static readonly NeedTable _needs = (NeedTable)AccessTools.Field(typeof(Logistics), "Needs").GetValue(null)!;

    /// <summary>
    /// Whether a sailor must not volunteer for a delivery.
    /// </summary>
    internal static bool Refuses(bool playerCrew, bool toOtherBase, bool automatic) =>
        playerCrew && toOtherBase && automatic;

    internal static bool Refuses(Human human, TaskBase task) =>
        task is StowTask { Storage: Structure destination } delivery
        && Refuses(!human.NonPlayableCharacter, destination.Parent != GameManager.PlayerGridBase, IsAutomatic(delivery));

    /// <summary>
    /// Whether the destination asked for the delivery itself, rather than the player ordering it.
    /// </summary>
    internal static bool IsAutomatic(StowTask delivery)
    {
        int need = _needs.IndexOfDelivery(delivery);
        return need >= 0 && !_needs[need].Ordered;
    }
}
