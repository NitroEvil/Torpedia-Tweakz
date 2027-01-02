#if DEBUG
using System.Linq.Expressions;
using System.Reflection;
using Brutal.ImGuiApi.Abstractions;
using HarmonyLib;
using Torpedia;
using Torpedia.App;
using Torpedia.Commands;

namespace TorpediaTweakz;

/// <summary>
/// Console commands the in-game tests drive the game with.
/// </summary>
internal static class TestHooks
{
    private const int _pileSize = 3;

    private static GridBase Vessel => GameManager.PlayerGridBase;

    private static SolidFuelEngine Generator => Vessel.Devices.OfType<SolidFuelEngine>().First();

    private static ResourceDef Coal => (ResourceDef)GameBoot.Defs.Find<ThingDef>("Coal");

    internal static void Register(object owner)
    {
        foreach (MethodInfo method in typeof(TestHooks).GetMethods(BindingFlags.Static | BindingFlags.NonPublic))
        {
            if (method.GetCustomAttribute<TerminalActionAttribute>() is not null)
            {
                Type type = Expression.GetDelegateType([.. method.GetParameters().Select(parameter => parameter.ParameterType), typeof(void)]);
                GameConsole.Terminal.Register(method.CreateDelegate(type), owner);
            }
        }
    }

    [TerminalAction("tweakzcoal", "switch the generator off and put more coal beside it than it holds, in piles of three")]
    private static void PlaceCoal()
    {
        SolidFuelEngine generator = Generator;
        generator.IsOn = false;
        int piles = generator.SlotCount * Coal.ResolvedMaxQuantity / _pileSize + 2;
        for (int i = 0; i < piles; i++)
        {
            Item pile = ThingCreator.Create(Vessel, generator.LocalGridCoord, Coal);
            pile.Quantity = _pileSize;
            pile.SetCurrentParent();
        }
        Say($"coal: placed {piles} piles");
    }

    [TerminalAction("tweakzfill", "set the refuel setting: tweakzfill <true|false>")]
    private static void Fill(bool on)
    {
        RefuelFill.Enabled!.Value = on;
        Say($"fill: {RefuelFill.Enabled.Value}");
    }

    [TerminalAction("tweakzrefuel", "order what the generator's Refuel row orders")]
    private static void Refuel()
    {
        object?[] found = [0];
        Resource? fuel = (Resource?)AccessTools.Method(typeof(SolidFuelEngine), "FindRefuel").Invoke(Generator, found);
        Say($"refuel: {fuel is not null && Logistics.OrderByPlayer(Generator, fuel, (int)found[0]!)}");
    }

    [TerminalAction("tweakzstop", "stop the sailor bringing the generator fuel, as Stop on their menu does")]
    private static void Stop()
    {
        StowTask? delivery = Vessel.Crew.Select(human => human.Task).OfType<StowTask>().FirstOrDefault(task => ReferenceEquals(task.Storage, Generator));
        if (delivery is not null)
        {
            delivery.StoppedByPlayer = true;
            delivery.Cancel();
        }
        Say($"stop: {delivery is not null}");
    }

    [TerminalAction("tweakzlastunit", "switch the generator on with its last unit of coal just lit and none left to follow it")]
    private static void BurnLastUnit()
    {
        SolidFuelEngine generator = Generator;
        generator.PoweredTicks = generator.Fuels[0].PowerTicks;
        generator.IsOn = true;
        Say($"last unit: {generator.IsOn}");
    }

    [TerminalAction("tweakzgenerator", "print what the generator holds, and how many more units of coal it takes")]
    private static void State()
    {
        SolidFuelEngine generator = Generator;
        List<Resource> stacks = [.. generator.StoredItems.OfType<Resource>()];
        int free = stacks.Sum(stack => stack.FreeQuantity) + (generator.SlotCount - stacks.Count) * Coal.ResolvedMaxQuantity;
        Say($"generator: on={generator.IsOn} fuel={stacks.Sum(stack => stack.Quantity)} slots={stacks.Count}/{generator.SlotCount} free={free} inbound={Logistics.IsInbound(generator)}");
    }

    private static void Say(string text) => Brutal.Logging.DefaultCategory.Log.Info("tweakz test: " + text, nameof(Say), nameof(TestHooks), 0);
}

/// <summary>The popup would block every load after a rebuild.</summary>
[HarmonyPatch("Torpedia.Ui.ModsChangedPopup", "OpenIfChanged")]
internal static class LoadPastChangedMods
{
    private static bool Prefix(ref bool __result)
    {
        __result = false;
        return false;
    }
}
#endif
