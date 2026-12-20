using TorpediaML;

namespace TorpediaTweakz;

public sealed class TweakzMod : ITorpediaMod
{
    public void OnLoad(ModContext context)
    {
        SailorDrive.Enabled = context.Settings.Toggle("wsad", "Move a drafted sailor with movement keys (WASD)", false);
        HarvestGear.SwapTools = context.Settings.Toggle("swap-tools", "Swap in a tool from the backpack when harvesting", true);
        BeltSlot.Enabled = context.Settings.Toggle("belt-slot", "Wear a mining belt and a backpack together (applies after a restart)", true);
        HarvestGear.StashItems = context.Settings.Toggle("stash-items", "Put harvest and pickups in the backpack", true);
        StowSweep.Enabled = context.Settings.Toggle("stow-sweep", "Gather nearby stow items in one trip", true);
        FogHarvest.Enabled = context.Settings.Toggle("fog-harvest", "Order things in explored fog", true);
        HarvestKeep.Enabled = context.Settings.Toggle("keep-harvest", "Keep a harvest order when the sailor is called away", true);
        context.Harmony.PatchAll(typeof(TweakzMod).Assembly);
    }
}
