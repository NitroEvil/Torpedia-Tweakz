using System.Runtime.CompilerServices;
using Torpedia;

namespace TorpediaTweakz;

/// <summary>
/// A harvest order stays on its target, with its progress, when its sailor is called away. The order goes back to
/// the work pool for any free sailor, as the game does when a sailor leaves a job for air or food. It still ends
/// when the target is fully harvested or gone, or when the player stops it.
/// </summary>
internal static class HarvestKeep
{
    /// <summary>The player's mod setting. Off leaves harvest orders to the game.</summary>
    internal static TorpediaML.ModSetting<bool>? Enabled;

    /// <summary>Above zero while the game ends a sailor's task to give them something else to do.</summary>
    internal static int Interrupting;

    // Orders a drafted sailor ended because their hands are full and their packs will not take the haul.
    private static readonly ConditionalWeakTable<HarvestTask, HarvestTask> _handsFull = new();

    /// <summary>Whether a harvest order being ended is kept for another sailor rather than cleared.</summary>
    internal static bool Keeps(bool enabled, bool calledAway, TaskResult state, bool targetAlive) =>
        enabled && calledAway && state == TaskResult.Cancelled && targetAlive;

    /// <summary>
    /// Marks an order a drafted sailor ended at work because their hands and packs are full. With the tool in
    /// hand and the sailor still on the task, that is the only reason the game ends it there.
    /// </summary>
    internal static void AfterExecute(HarvestTask task, TaskResult result)
    {
        Human agent = task.Agent;
        if (result == TaskResult.Cancelled && agent && agent.Drafted && agent.Task == task && task.IsWorking
            && agent.CarriedItem is Stackable { HasFreeSpace: false }
            && (RequiredTools.For(task.Target) is not { } tool || RequiredTools.Has(agent, tool)))
        {
            _handsFull.AddOrUpdate(task, task);
        }
    }

    /// <summary>
    /// Before the game clears a harvest order. A kept order lets its sailor go and waits in the pool, still on its
    /// target, as the game leaves one after its sailor leaves for a need. False lets the game clear it.
    /// </summary>
    internal static bool KeepOnClear(HarvestTask task)
    {
        bool handsFull = _handsFull.Remove(task);
        if (!Keeps(Enabled is not { Value: false }, Interrupting > 0 || handsFull, task.State, task.Target is { IsDestroying: false }))
        {
            return false;
        }
        task.ReleaseAgent();
        task.State = TaskResult.Running;
        task.Target.BeingHarvested = false;
        return true;
    }
}
