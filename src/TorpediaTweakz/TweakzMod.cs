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
        StowSweep.KeepFood = context.Settings.Toggle("keep-food", "Crew keep food in their packs", true);
        StowSweep.KeepMedical = context.Settings.Toggle("keep-medical", "Crew keep bandages and medicine in their packs", true);
        StowSweep.KeepSupplies = context.Settings.Toggle("keep-supplies", "Crew keep ammunition and repair kits in their packs", true);
        FogHarvest.Enabled = context.Settings.Toggle("fog-harvest", "Order things in explored fog", true);
        HarvestKeep.Enabled = context.Settings.Toggle("keep-harvest", "Keep a harvest order when the sailor is called away", true);
        RefuelFill.Enabled = context.Settings.Toggle("refuel-fill", "Refuel fills a generator to the top", true);
#if DEBUG
        TestHooks.Register(this);
#endif
        context.Harmony.PatchAll(typeof(TweakzMod).Assembly);
    }
}
