using HarmonyLib;
using Torpedia;

namespace TorpediaTweakz;

/// <summary>
/// A refuel order on a generator is one delivery of one pile in the game. Here each delivery that lands is followed
/// by the next, carried by the same sailor, until the generator is full or no fuel is left in reach. Stopping a
/// delivery ends it, as a stopped delivery never lands.
/// </summary>
internal static class RefuelFill
{
    private delegate Resource? FindRefuel(SolidFuelEngine engine, out int quantity);

    private static readonly FindRefuel _findRefuel =
        AccessTools.MethodDelegate<FindRefuel>(AccessTools.Method(typeof(SolidFuelEngine), "FindRefuel"));

    private static readonly Func<SolidFuelEngine, Item, int, Human, Human?, bool> _order =
        AccessTools.MethodDelegate<Func<SolidFuelEngine, Item, int, Human, Human?, bool>>(
            AccessTools.GetDeclaredMethods(typeof(Logistics))
                .Single(method => method.Name == "Order" && method.GetParameters().Length == 5)
                .MakeGenericMethod(typeof(SolidFuelEngine)));

    /// <summary>
    /// Generators a delivery has just landed in, with its carrier and the operator to send back afterwards. The next
    /// order waits for the logistics tick, because the finished delivery still holds its carrier when it lands.
    /// </summary>
    private static readonly List<(SolidFuelEngine Engine, Human Carrier, Human? Operator)> _landed = [];

    internal static TorpediaML.ModSetting<bool>? Enabled;

    /// <summary>
    /// Whether a delivery that landed is followed by another.
    /// </summary>
    internal static bool Continues(bool playerCrew, bool toOtherBase, bool automatic) =>
        playerCrew && !(toOtherBase && automatic);

    internal static void Landed(StowTask delivery)
    {
        if (Enabled is not { Value: false }
            && delivery is { Storage: SolidFuelEngine engine, Agent: Human carrier }
            && Continues(!carrier.NonPlayableCharacter, engine.Parent != GameManager.PlayerGridBase, ForeignSupply.IsAutomatic(delivery)))
        {
            _landed.Add((engine, carrier, delivery.ResumeOperator));
        }
    }

    internal static void OrderNext()
    {
        foreach ((SolidFuelEngine engine, Human carrier, Human? resumeOperator) in _landed)
        {
            if (!engine.IsDestroying && !carrier.IsDead && _findRefuel(engine, out int quantity) is Resource fuel)
            {
                _order(engine, fuel, quantity, carrier, resumeOperator);
            }
        }
        _landed.Clear();
    }
}
