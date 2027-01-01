using System.Reflection;
using HarmonyLib;
using Torpedia;
using Torpedia.InputSystem;
using Torpedia.Tasks;

namespace TorpediaTweakz;

/// <summary>Runs sailor driving and box selection once a frame, after the cursor has settled what is selected.</summary>
[HarmonyPatch(typeof(CursorManager), nameof(CursorManager.Update))]
internal static class CrewControlEachFrame
{
    private static void Postfix()
    {
        SailorDrive.Drive();
        CrewSelection.Update();
    }
}

/// <summary>
/// Crew group members count as selected, so their cards in the crew bar light up as a single selected
/// sailor's does. The game only reads this flag for that bar, debug staging, and a guest leaving.
/// </summary>
[HarmonyPatch(typeof(Human), nameof(Human.IsSelectedHuman), MethodType.Getter)]
internal static class GroupCardsShowSelected
{
    private static void Postfix(Human __instance, ref bool __result) =>
        __result = __result || CursorManager.Instance.IsInGroup(__instance);
}

/// <summary>
/// Picking one sailor, from a crew bar card or the crew overview, selects only that sailor. The game leaves
/// any crew group in place, which would keep the rest selected.
/// </summary>
[HarmonyPatch(typeof(GameManager), nameof(GameManager.CycleSelectedHuman))]
internal static class PickingOneSailorEndsGroup
{
    private static void Prefix() => CursorManager.Instance.ClearSelectedThing();
}

[HarmonyPatch(typeof(CursorManager), nameof(CursorManager.DrawSelectedThing))]
internal static class DrawSelectionBox
{
    private static void Postfix() => CrewSelection.Draw();
}

/// <summary>
/// A right-click that hits nothing, with only crew selected, is a move order to that spot. The game would
/// open a menu whose Move row does the same for one sailor and nothing for a group.
/// </summary>
[HarmonyPatch(typeof(CursorManager), nameof(CursorManager.OpenInteractionMenu))]
internal static class RightClickMovesSelectedCrew
{
    private static bool Prefix(CursorManager __instance, Thing target)
    {
        CrewSelection.RememberGroup(__instance, target);
        return target || !CrewSelection.MoveToClick(__instance);
    }
}

/// <summary>The Attack row of a creature's menu orders the whole crew group that was selected when the menu opened.</summary>
[HarmonyPatch(typeof(Creature), nameof(Creature.OnInteraction))]
internal static class AttackOrdersWholeGroup
{
    private static bool Prefix(Creature __instance, InteractionObject interaction, bool doInteraction, ref InteractionResult __result)
    {
        if (!doInteraction || interaction.Interaction != Interaction.Attack || !CrewSelection.AttackWithGroup(__instance))
        {
            return true;
        }
        __result = InteractionResult.Enabled;
        return false;
    }
}

/// <summary>
/// A tool in the sailor's own pack counts as one they can get, for the Harvest menu row and for crew
/// volunteering. The game only looks at loose tools on the ship.
/// </summary>
[HarmonyPatch(typeof(RequiredTools), nameof(RequiredTools.FindFree))]
internal static class PackToolCountsAsFree
{
    private static void Postfix(Human human, ThingDef tool, ref Equipment? found, ref bool __result)
    {
        if (!__result && HarvestGear.PackTool(human, tool) is { } packed)
        {
            found = packed;
            __result = true;
        }
    }
}

/// <summary>
/// A pick up or stow-in-pouch order by a sailor whose hand is full puts the item straight into their pack, when
/// the pack takes it and has room, so the held item is not dropped. Otherwise the game swaps them as before.
/// Orders that equip or wear the item on arrival are left alone.
/// </summary>
[HarmonyPatch(typeof(PickUpTask), "TryPickup")]
internal static class PickUpGoesInPackWhenHandFull
{
    private static readonly AccessTools.FieldRef<PickUpTask, Action<Item, Human>?> _onFinished =
        AccessTools.FieldRefAccess<PickUpTask, Action<Item, Human>?>("_onFinished");

    private static readonly Action<Item, Human> _storeInPouch =
        (Action<Item, Human>)AccessTools.Field(typeof(Human), "StoreInPouchAction").GetValue(null)!;

    private static bool Prefix(PickUpTask __instance, ref ActionResult __result)
    {
        Human human = __instance.Human;
        Item item = __instance.Item;
        Action<Item, Human>? then = _onFinished(__instance);
        if (!HarvestGear.Stashing || __instance.GetType() != typeof(PickUpTask) || (then is not null && then != _storeInPouch)
            || human.CarriedItem is not { } held || ReferenceEquals(held, item)
            || !BeltSlot.AnyPackTakes(human, item))
        {
            return true;
        }
        item.Unassign(__instance);
        if (!human.StoreInPouch(item))
        {
            return true;
        }
        __result = ActionResult.Success;
        return false;
    }
}

/// <summary>
/// A sailor whose job has them pick something up puts what they hold in a pack with room for it. The game drops it
/// on the floor.
/// </summary>
[HarmonyPatch(typeof(Human), nameof(Human.TryPickUp), [typeof(Item)])]
internal static class HeldItemGoesInPackBeforePickUp
{
    private static void Prefix(Human __instance, Item item)
    {
        if (HarvestGear.Stashing && __instance.CarriedItem is { } held && !ReferenceEquals(held, item))
        {
            __instance.StoreInPouch(held);
        }
    }
}

[HarmonyPatch(typeof(HarvestTask), nameof(HarvestTask.OnExecute))]
internal static class HarvestTakesToolFromPack
{
    private static void Prefix(HarvestTask __instance) => HarvestGear.BeforeExecute(__instance);
}

/// <summary>
/// A required tool in the sailor's pack is not fetched before the walk, as the game would, so it is not in hand
/// until the sailor reaches the target.
/// </summary>
[HarmonyPatch(typeof(HarvestTask), "MissingTool")]
internal static class PackToolWaitsForArrival
{
    private static void Postfix(HarvestTask __instance, ref ThingDef? __result)
    {
        if (__result is not null && HarvestGear.SwapsOnArrival(__instance, __result))
        {
            __result = null;
        }
    }
}

[HarmonyPatch(typeof(HarvestTask), nameof(HarvestTask.Clear))]
internal static class HarvestEndRestoresGear
{
    private static void Postfix(HarvestTask __instance) => HarvestGear.AfterClear(__instance);
}

/// <summary>
/// A harvest order ended while its sailor is called away waits for another sailor instead. The gear swap above
/// is still undone for the sailor who leaves, as postfixes run when the original is skipped.
/// </summary>
[HarmonyPatch(typeof(HarvestTask), nameof(HarvestTask.Clear))]
internal static class HarvestKeptWhenCalledAway
{
    private static bool Prefix(HarvestTask __instance) => !HarvestKeep.KeepOnClear(__instance);
}

[HarmonyPatch(typeof(HarvestTask), nameof(HarvestTask.OnExecute))]
internal static class HarvestKeptWhenDraftedHandsFull
{
    private static void Postfix(HarvestTask __instance, TaskResult __result) => HarvestKeep.AfterExecute(__instance, __result);
}

/// <summary>
/// The game ends a sailor's task when it seats another task on them, on a move order, and when they collapse
/// from exhaustion. <c>Seat</c> is only ever closed over <see cref="Human"/> in the game.
/// </summary>
[HarmonyPatch]
internal static class SailorCalledAway
{
    private static IEnumerable<MethodBase> TargetMethods() =>
    [
        AccessTools.Method(typeof(Torpedia.Tasks.PathTaskBase<Human>), "Seat"),
        AccessTools.Method(typeof(Agent), nameof(Agent.PlayerOverridePath)),
        AccessTools.Method(typeof(Human), "HandleSleeping"),
    ];

    private static void Prefix() => HarvestKeep.Interrupting++;

    private static Exception? Finalizer(Exception? __exception)
    {
        HarvestKeep.Interrupting--;
        return __exception;
    }
}

/// <summary>Drafting a sailor ends their task.</summary>
[HarmonyPatch(typeof(Human), nameof(Human.OnInteraction))]
internal static class DraftCallsSailorAway
{
    private static void Prefix(InteractionObject interaction, bool doInteraction, out bool __state)
    {
        __state = doInteraction && interaction.Interaction == Interaction.Draft;
        if (__state)
        {
            HarvestKeep.Interrupting++;
        }
    }

    private static Exception? Finalizer(Exception? __exception, bool __state)
    {
        if (__state)
        {
            HarvestKeep.Interrupting--;
        }
        return __exception;
    }
}

/// <summary>
/// The submarine reads the move keys whenever its helm is manned. While those keys drive a sailor, it sees them
/// as released, so one key press never moves both.
/// </summary>
[HarmonyPatch]
internal static class SubIgnoresMoveKeysWhileSailorDriven
{
    private static IEnumerable<MethodBase> TargetMethods() =>
    [
        AccessTools.Method(typeof(Submarine), nameof(Submarine.FixedUpdate)),
        AccessTools.Method(typeof(Submarine), "UpdateThrottleInput"),
    ];

    private static void Prefix(out (bool Down, bool Pressed)[]? __state)
    {
        __state = null;
        if (SailorDrive.Target() is null)
        {
            return;
        }
        Binding[] keys = Keys();
        __state = new (bool, bool)[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            __state[i] = (keys[i].IsDown, keys[i].WasPressedThisFrame);
            keys[i].IsDown = false;
            keys[i].WasPressedThisFrame = false;
        }
    }

    private static void Finalizer((bool Down, bool Pressed)[]? __state)
    {
        if (__state == null)
        {
            return;
        }
        Binding[] keys = Keys();
        for (int i = 0; i < keys.Length; i++)
        {
            (keys[i].IsDown, keys[i].WasPressedThisFrame) = __state[i];
        }
    }

    private static Binding[] Keys() => [Controls.MoveUp, Controls.MoveDown, Controls.MoveLeft, Controls.MoveRight];
}

[HarmonyPatch(typeof(SlotTypeDef), nameof(SlotTypeDef.BuildDefaultItemLists))]
internal static class MiningBeltGoesInBeltSlot
{
    private static void Prefix() => BeltSlot.MoveBeltDef();
}

[HarmonyPatch(typeof(PortableChest), nameof(PortableChest.PopulateStorageController))]
internal static class MiningBeltTakesCoal
{
    private static void Prefix(PortableChest __instance) => BeltSlot.AddCoal(__instance);
}

/// <summary>The game's one pack is the backpack. The belt answers only while <see cref="BeltSlot.Viewing"/> is set.</summary>
[HarmonyPatch(typeof(Human), nameof(Human.Pouch), MethodType.Getter)]
internal static class PouchIsTheBackpack
{
    private static void Postfix(Human __instance, ref PortableChest? __result)
    {
        if (BeltSlot.IsViewing)
        {
            __result = BeltSlot.Viewing;
        }
        else if (BeltSlot.IsBelt(__result))
        {
            __result = BeltSlot.BackpackOf(__instance);
        }
    }
}

[HarmonyPatch("Torpedia.Ui.CrewUi", "DrawPouchRow")]
internal static class InventoryDrawsBeltRow
{
    private static void Postfix(Human crew, float cell) => BeltSlot.DrawBeltRow(crew, cell);
}

/// <summary>Room in the inventory panel for the belt row, the same height the game gives the pack row.</summary>
[HarmonyPatch("Torpedia.Ui.CrewUi", "InventoryHeight")]
internal static class InventoryMakesRoomForBelt
{
    private static void Postfix(Human crew, ref float __result)
    {
        if (BeltSlot.SlotOf(crew) is null)
        {
            return;
        }
        Brutal.ImGuiApi.ImGuiStylePtr style = Brutal.ImGuiApi.ImGui.GetStyle();
        __result += Torpedia.Ui.UiMetrics.SquareButtonSizeScaled.X * 2f + style.WindowPadding.Y * 2f + style.ItemSpacing.Y;
    }
}

/// <summary>Storing an item in "the pack" tries the belt, then the backpack.</summary>
[HarmonyPatch]
internal static class PackStoringTriesBeltFirst
{
    private static readonly string[] _names = ["TryPouch", "CanStoreInPouch", "StoreInPouch"];

    private static readonly Dictionary<MethodBase, Func<Human, Item, bool>> _calls = new();

    private static IEnumerable<MethodBase> TargetMethods() =>
        _names.Select(name => (MethodBase)AccessTools.Method(typeof(Human), name, [typeof(Item)]));

    private static bool Prefix(Human __instance, Item item, MethodBase __originalMethod, ref bool __result)
    {
        if (!_calls.TryGetValue(__originalMethod, out Func<Human, Item, bool>? call))
        {
            call = AccessTools.MethodDelegate<Func<Human, Item, bool>>((MethodInfo)__originalMethod);
            _calls[__originalMethod] = call;
        }
        return !BeltSlot.BeltThenBackpack(__instance, () => call(__instance, item), out __result);
    }
}

[HarmonyPatch(typeof(Human), nameof(Human.StashCarriedInPouch))]
internal static class StashTriesBeltFirst
{
    private static readonly Func<Human, bool> _stash =
        AccessTools.MethodDelegate<Func<Human, bool>>(AccessTools.Method(typeof(Human), nameof(Human.StashCarriedInPouch)));

    private static bool Prefix(Human __instance, ref bool __result) =>
        !BeltSlot.BeltThenBackpack(__instance, () => _stash(__instance), out __result);
}

/// <summary>The game finds and takes items out of "the pack". For an item on the belt, that pack is the belt.</summary>
[HarmonyPatch]
internal static class BeltItemsCountAsInPack
{
    private static IEnumerable<MethodBase> TargetMethods() =>
    [
        AccessTools.Method(typeof(Human), nameof(Human.MoveToHand), [typeof(Item)]),
        AccessTools.Method(typeof(Human), nameof(Human.IsInPouch), [typeof(Item)]),
        AccessTools.Method(typeof(Human), nameof(Human.IsOwn), [typeof(Item)]),
    ];

    private static void Prefix(Human __instance, Item item, out bool __state) => __state = BeltSlot.ViewBeltFor(__instance, item);

    private static Exception? Finalizer(Exception? __exception, bool __state)
    {
        if (__state)
        {
            BeltSlot.EndView();
        }
        return __exception;
    }
}

[HarmonyPatch(typeof(Human), nameof(Human.OnFinishedLoading))]
internal static class LoadedSailorKeepsOnePackWhenBeltOff
{
    private static void Postfix(Human __instance) => BeltSlot.DropSecondPack(__instance);
}

/// <summary>The backpack row drops items into the backpack only, as the belt row does into the belt.</summary>
[HarmonyPatch("Torpedia.Ui.CrewUi", "DrawPouchRow")]
internal static class BackpackRowUsesBackpack
{
    private static void Prefix(Human crew, out bool __state) => __state = BeltSlot.ViewBackpackRow(crew);

    private static Exception? Finalizer(Exception? __exception, bool __state)
    {
        if (__state)
        {
            BeltSlot.EndView();
        }
        return __exception;
    }
}

/// <summary>While a pack row is drawn, an item in the sailor's other pack is theirs to drag into it.</summary>
[HarmonyPatch(typeof(Item), nameof(Item.IsOwnedBy))]
internal static class OtherPackItemsAreOwned
{
    private static void Postfix(Item __instance, Human human, ref bool __result) =>
        __result = __result || (human is not null && BeltSlot.InOtherPack(human, __instance));
}

[HarmonyPatch(typeof(Human), nameof(Human.StoreInPouch))]
internal static class PackToPackMoveLeavesOldPack
{
    private static void Prefix(Human __instance, Item item) => BeltSlot.LeaveOtherPack(__instance, item);
}

/// <summary>
/// Harvest yield goes into the belt, then the backpack, and only what neither takes goes to the hand. The game
/// fills an empty hand first.
/// </summary>
[HarmonyPatch(typeof(Human), nameof(Human.ReceiveYield))]
internal static class YieldGoesInPacksFirst
{
    internal static readonly Func<Human, Item, bool> TryPouch =
        AccessTools.MethodDelegate<Func<Human, Item, bool>>(AccessTools.Method(typeof(Human), "TryPouch", [typeof(Item)]));

    private static bool Prefix(Human __instance, Item item)
    {
        item.WorkHaul = true;
        return !(HarvestGear.Stashing && TryPouch(__instance, item));
    }
}

/// <summary>
/// Harvest and salvage started with something in hand give their yield only to a hand stack of the same kind,
/// and leave the rest where it spawned. That rest goes into the belt, then the backpack, instead.
/// </summary>
[HarmonyPatch(typeof(Human), "ReceiveHarvestYield")]
internal static class HarvestYieldWithHandFullGoesInPacks
{
    private static void Postfix(Human __instance, Item item, Item? startingHand)
    {
        if (HarvestGear.Stashing && startingHand is not null && item && !item.IsDestroying && item.Quantity > 0
            && item.StoredParent is null)
        {
            item.WorkHaul = true;
            if (!YieldGoesInPacksFirst.TryPouch(__instance, item))
            {
                item.WorkHaul = false;
            }
        }
    }
}

/// <summary>
/// Haul stays marked as haul in a pack, and through a save, so it can be told from the sailor's own things. The
/// game keeps the mark only in the hand.
/// </summary>
[HarmonyPatch(typeof(Item), nameof(Item.SetInStorageProperties))]
internal static class HaulStaysMarkedInPack
{
    private static void Prefix(Item __instance, out bool __state) => __state = __instance.WorkHaul;

    private static void Postfix(Item __instance, Thing storedParent, bool __state)
    {
        if (storedParent is PortableChest)
        {
            __instance.WorkHaul = __state;
        }
    }
}

/// <summary>A pack stack that haul is added to becomes haul.</summary>
[HarmonyPatch(typeof(Stackable), nameof(Stackable.Merge))]
internal static class HaulMarksPackStack
{
    private static void Prefix(Stackable __instance, out int __state) => __state = __instance.Quantity;

    private static void Postfix(Stackable __instance, Item item, int __state)
    {
        if (item.WorkHaul && __instance.StoredParent is PortableChest && __instance.Quantity > __state)
        {
            __instance.WorkHaul = true;
        }
    }
}

/// <summary>
/// Haul stashed from the hand is put down before it enters the pack, which clears its mark. This runs before the
/// other patches on the same method, which can also put it down.
/// </summary>
[HarmonyPatch(typeof(Human), nameof(Human.StoreInPouch))]
internal static class StashedHaulStaysMarked
{
    private static Item? _haul;

    [HarmonyPriority(Priority.First)]
    private static void Prefix(Item item) => _haul = item is { WorkHaul: true } ? item : null;

    private static void Finalizer() => _haul = null;

    [HarmonyPatch(typeof(PortableChest), nameof(PortableChest.SetInStorage))]
    private static class OnEntry
    {
        private static void Prefix(Item item)
        {
            if (item is not null && ReferenceEquals(item, _haul))
            {
                item.WorkHaul = true;
            }
        }
    }
}

/// <summary>
/// The game has an idle sailor aboard stow haul from the hand. Food held there first fills an empty Food slot. With
/// no haul in hand, they stow the cargo in their packs.
/// </summary>
[HarmonyPatch(typeof(Human), nameof(Human.StowWorkHaul))]
internal static class IdleSailorStowsPackHaul
{
    private static void Prefix(Human __instance) => StowSweep.SettleHeldFood(__instance);

    private static void Postfix(Human __instance, ref bool __result) =>
        __result = __result || StowSweep.StowPackHaul(__instance);
}

[HarmonyPatch(typeof(SalvageTask), "Finish")]
internal static class FullSailorStowsBetweenSalvage
{
    private static void Postfix(SalvageTask __instance) => StowSweep.AfterSalvage(__instance);
}

[HarmonyPatch(typeof(Item), nameof(Item.OnInteraction))]
internal static class PackItemHasStow
{
    private static bool Prefix(Item __instance, InteractionObject interaction, bool doInteraction, ref InteractionResult __result)
    {
        if (interaction.Interaction != Interaction.Stow || PackMenu.StowItem(__instance, doInteraction) is not { } result)
        {
            return true;
        }
        __result = result;
        return false;
    }
}

/// <summary>A worn pack uses the game's <see cref="Interaction.StowAll"/>, which no item answers to.</summary>
[HarmonyPatch(typeof(PortableChest), nameof(PortableChest.OnInteraction))]
internal static class WornPackHasStowContents
{
    private static bool Prefix(PortableChest __instance, InteractionObject interaction, bool doInteraction, ref InteractionResult __result)
    {
        if (interaction.Interaction != Interaction.StowAll)
        {
            return true;
        }
        __result = PackMenu.StowAll(__instance, doInteraction);
        return false;
    }
}

[HarmonyPatch(typeof(GameStrings), nameof(GameStrings.FindGameStringFromEnum))]
internal static class StowContentsLabel
{
    private static void Postfix(Interaction interaction, IInteractionTarget thing, ref GameString __result)
    {
        if (interaction == Interaction.StowAll && thing is PortableChest)
        {
            __result = PackMenu.StowContents;
        }
    }
}

/// <summary>A stow order's search for more of the held kind reaches as far as a short walk, not a straight line.</summary>
[HarmonyPatch(typeof(Items), nameof(Items.NearestGather))]
internal static class StowGatherReachIsWalked
{
    private static bool Prefix(GridBase vessel, Torpedia.Util.KeyHash prefabHash, Human crew, GatherKind kind, ref Item? __result) =>
        !StowSweep.NextOfKind(vessel, prefabHash, crew, kind, out __result);
}

[HarmonyPatch(typeof(StowTask), "AimAtNextPile")]
internal static class StowGathersOtherKindsForPacks
{
    private static void Postfix(StowTask __instance, ref bool __result) => __result = __result || StowSweep.AimAtOther(__instance);
}

[HarmonyPatch(typeof(StowTask), "TakePile")]
internal static class StowPutsOtherKindsInPacks
{
    private static bool Prefix(StowTask __instance) => !StowSweep.TakeIntoPack(__instance);
}

[HarmonyPatch(typeof(StowTask), nameof(StowTask.Clear))]
internal static class StowEndUnloadsPacks
{
    private static void Prefix(StowTask __instance, out (Human? Agent, bool Finished) __state) =>
        __state = (__instance.Agent, __instance.State == TaskResult.Finished);

    private static void Postfix(StowTask __instance, (Human? Agent, bool Finished) __state) =>
        StowSweep.AfterClear(__instance, __state.Agent, __state.Finished);
}

[HarmonyPatch(typeof(StowTask), nameof(StowTask.ReleaseAgent))]
internal static class StowReleasePutsPacksDown
{
    private static void Prefix(StowTask __instance) => StowSweep.BeforeRelease(__instance);
}

/// <summary>
/// The thing under the mouse, and the menu drawn for it, may be in explored fog. The hover outline and
/// tooltip check fog themselves, so they still leave it unmarked.
/// </summary>
[HarmonyPatch]
internal static class ExploredFogCanBeClicked
{
    private static readonly MethodInfo _thingFog = AccessTools.Method(typeof(Thing), nameof(Thing.IsInFogOfWar));

    private static readonly MethodInfo _targetFog = AccessTools.Method(typeof(IInteractionTarget), nameof(IInteractionTarget.IsInFogOfWar));

    private static readonly MethodInfo _hidden = AccessTools.Method(typeof(FogHarvest), nameof(FogHarvest.Hidden));

    private static IEnumerable<MethodBase> TargetMethods() =>
    [
        AccessTools.Method(typeof(CursorManager), nameof(CursorManager.SortedCursorTarget)),
        AccessTools.Method(typeof(Interactions), nameof(Interactions.Draw)),
    ];

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.Calls(_thingFog) || instruction.Calls(_targetFog))
            {
                instruction.opcode = System.Reflection.Emit.OpCodes.Call;
                instruction.operand = _hidden;
            }
            yield return instruction;
        }
    }
}

/// <summary>Area orders, such as harvest, attack, salvage or stow by drag, take things in explored fog.</summary>
[HarmonyPatch(typeof(AreaOrder), "Seen")]
internal static class AreaOrdersReachExploredFog
{
    private static bool Prefix(Thing thing, ref bool __result)
    {
        __result = !FogHarvest.Hidden(thing);
        return false;
    }
}

/// <summary>
/// Player crew do not volunteer to refuel another base. This works around a bug in the game, seen in 0.1.6091.
/// Remove the patch, with <see cref="ForeignSupply"/>, once the game fixes it.
/// </summary>
[HarmonyPatch(typeof(Agents), "MayTake")]
internal static class CrewLeaveOtherBasesRefuelling
{
    private static void Postfix(Human human, TaskBase task, ref bool __result) =>
        __result = __result && !ForeignSupply.Refuses(human, task);
}

/// <summary>A fuel delivery that lands in a generator is followed by the next, until the generator is full.</summary>
[HarmonyPatch(typeof(StowTask), nameof(StowTask.OnFinished))]
internal static class RefuelCarriesOnUntilFull
{
    private static void Postfix(StowTask __instance) => RefuelFill.Landed(__instance);
}

/// <summary>Places the deliveries <see cref="RefuelCarriesOnUntilFull"/> asked for.</summary>
[HarmonyPatch(typeof(Logistics), nameof(Logistics.Tick))]
internal static class RefuelOrdersNextDelivery
{
    private static void Postfix() => RefuelFill.OrderNext();
}
