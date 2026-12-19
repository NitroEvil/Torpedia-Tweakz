using System.Runtime.CompilerServices;
using Torpedia;

namespace TorpediaTweakz;

/// <summary>
/// Lets a sailor harvest with a tool from their own backpack, swapping it into the hand slot for the job and
/// back afterwards, and puts a drafted harvester's last part-stack into the pack when the job ends.
/// </summary>
internal static class HarvestGear
{
    private sealed class Job
    {
        public Human? Harvester;
        public Equipment? Tool;
        public Equipment? Displaced;

        // The sailor whose pack was last looked at for a tool. A task can pass between sailors, so not a bool.
        public Human? CheckedFor;
    }

    private static readonly ConditionalWeakTable<HarvestTask, Job> _jobs = new();

    /// <summary>The player's mod setting for the tool swap. Off leaves tools to the game.</summary>
    internal static TorpediaML.ModSetting<bool>? SwapTools;

    /// <summary>The player's mod setting for putting harvest and pickups in the pack. Off leaves the hand to the game.</summary>
    internal static TorpediaML.ModSetting<bool>? StashItems;

    internal static bool Stashing => StashItems is not { Value: false };

    /// <summary>The tool of this def in the sailor's pack, when it can be swapped into its slot without dropping anything.</summary>
    internal static Equipment? PackTool(Human? human, ThingDef def)
    {
        PortableChest? pack = human?.Pouch;
        if (pack is null || SwapTools is { Value: false })
        {
            return null;
        }
        Equipment? tool = (Equipment?)pack.StoredItems.Find(item => item is Equipment && item.DefHash == def.Hash && !item.IsDestroying);
        return tool is not null && CanSwap(human!, pack, tool) ? tool : null;
    }

    /// <summary>
    /// The pack tool to use for this harvest: the required tool when the sailor lacks it, or with no tool
    /// required, the pack's fastest tool for this kind of work when it beats what the sailor holds.
    /// </summary>
    internal static Equipment? PackToolFor(Human human, IHarvestable target)
    {
        if (RequiredTools.For(target) is { } def)
        {
            return RequiredTools.Has(human, def) ? null : PackTool(human, def);
        }
        if (SwapTools is { Value: false } || target is not IAnimatedHarvest { MineableAnimation: var work } || human.Pouch is not { } pack)
        {
            return null;
        }
        List<Equipment> tools = pack.StoredItems.OfType<Equipment>()
            .Where(tool => !tool.IsDestroying && tool.EquipmentDef.HarvestSpeedFor(work) > 1f)
            .ToList();
        if (tools.Count == 0)
        {
            return null;
        }
        float held = human.EntityStorageController.GetOccupant(tools[0].SlotTypeDef) is Equipment inHand
            ? inHand.EquipmentDef.HarvestSpeedFor(work)
            : 1f;
        int best = Fastest(tools.ConvertAll(tool => tool.EquipmentDef.HarvestSpeedFor(work)), held);
        return best >= 0 && CanSwap(human, pack, tools[best]) ? tools[best] : null;
    }

    /// <summary>Index of the fastest speed that beats the one in hand, or -1 when none does.</summary>
    internal static int Fastest(IReadOnlyList<float> speeds, float held)
    {
        int best = -1;
        for (int i = 0; i < speeds.Count; i++)
        {
            if (speeds[i] > held && (best < 0 || speeds[i] > speeds[best]))
            {
                best = i;
            }
        }
        return best;
    }

    /// <summary>Whatever fills the tool's slot now is nothing, or something the pack is allowed to hold.</summary>
    private static bool CanSwap(Human human, PortableChest pack, Equipment tool)
    {
        Item? displaced = human.EntityStorageController.GetOccupant(tool.SlotTypeDef);
        return displaced is null || pack.StorageController.IsEnabled(displaced.DefHash);
    }

    internal static void BeforeExecute(HarvestTask task)
    {
        Human agent = task.Agent;
        if (agent is null || agent.Task != task || task.Target is null)
        {
            return;
        }
        Job job = _jobs.GetOrCreateValue(task);
        job.Harvester ??= agent;
        // Only at the target, so the walk or swim there keeps the gear in hand, such as a water scooter.
        if (!task.IsWorking || job.Tool is not null || ReferenceEquals(job.CheckedFor, agent))
        {
            return;
        }
        job.CheckedFor = agent;
        if (PackToolFor(agent, task.Target) is not { } tool)
        {
            return;
        }
        job.Displaced = agent.EntityStorageController.GetOccupant(tool.SlotTypeDef) as Equipment;
        job.Tool = tool;
        Swap(agent, agent.Pouch, tool, job.Displaced);
    }

    /// <summary>A required tool waiting in the agent's pack, which is swapped in on arrival rather than fetched beforehand.</summary>
    internal static bool SwapsOnArrival(HarvestTask task, ThingDef missing) =>
        !task.IsWorking && PackTool(task.Agent, missing) is not null;

    internal static void AfterClear(HarvestTask task)
    {
        if (!_jobs.TryGetValue(task, out Job? job))
        {
            return;
        }
        _jobs.Remove(task);
        Human? human = job.Harvester;
        if (human is null || !human || human.IsDestroying || human.IsDead)
        {
            return;
        }
        if (Stashing && human.Drafted && human.CarriedItem is { WorkHaul: true })
        {
            human.StashCarriedInPouch();
        }
        PortableChest? pack = human.Pouch;
        if (job.Tool is not { } tool || pack is null || !human.StoredItems.Contains(tool))
        {
            return;
        }
        if (job.Displaced is { } displaced)
        {
            if (ReferenceEquals(displaced.StoredParent, pack))
            {
                Swap(human, pack, displaced, tool);
            }
        }
        else
        {
            human.DropFromStorage(tool);
            Store(human, pack, tool);
        }
    }

    /// <summary>Equips an item from the pack. The game's equip drops what filled the slot, which goes into the pack.</summary>
    private static void Swap(Human human, PortableChest pack, Equipment fromPack, Equipment? intoPack)
    {
        pack.DropFromStorage(fromPack);
        human.Equip(fromPack);
        if (intoPack is not null)
        {
            Store(human, pack, intoPack);
        }
    }

    private static void Store(Human human, PortableChest pack, Item item)
    {
        if (!pack.SetInStorage(item))
        {
            human.HoldOrDrop(item);
        }
    }
}
