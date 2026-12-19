using Torpedia;

namespace TorpediaTweakz;

/// <summary>
/// Things in fog the crew has already explored can be right-clicked and ordered, such as a dead fish to harvest,
/// a live one to attack or a wreck to salvage. Things in fog never seen stay hidden. Outlines, tooltips and bars
/// keep the game's own rule, so nothing in fog stands out more than the game draws it.
/// </summary>
internal static class FogHarvest
{
    internal static TorpediaML.ModSetting<bool>? Enabled;

    internal static bool Hidden(IInteractionTarget target) =>
        target.IsInFogOfWar()
        && (Enabled is { Value: false } || target is not Thing thing || VisibilitySystem.IsUnseen(thing.WorldPosition));
}
