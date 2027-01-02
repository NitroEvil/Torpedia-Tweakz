# Torpedia Tweakz

Crew control tweaks for Torpedia, aimed at cave diving.

## Drive a sailor with the move keys

Select one sailor and draft them. The move keys (W, A, S, D unless rebound) now move that sailor, on deck,
on land and in the water. While they do, the submarine ignores those keys, even with the helm manned.
Deselect or undraft the sailor and the keys steer the submarine again. A sailor operating the helm or
another device is never moved this way.

Turn this on with "Move a drafted sailor with movement keys (WASD)" in the mod's settings. It is off by default.

## Box select and right-click to move

Drag a box with the left mouse button to select every sailor inside it. With only crew selected, one sailor
or many, a right-click on open ground sends them there at once instead of opening the menu. A group fans out
over neighbouring cells. Right-click on a thing, such as an ore vein or a device, still opens its menu.

Each selected sailor shows their route line, and their card in the crew bar lights up. A box selection never
opens the inventory panel. Choose Attack on a creature's menu and every selected sailor attacks it.

## Tools and haul from the backpack

A sailor ordered to harvest uses a tool from their own backpack when the job needs one they are not holding.
It also counts for the Harvest menu. A job that needs no tool, such as cutting kelp, uses the backpack's
fastest tool for it, such as a harvesting knife. The tool goes into the tool slot once the sailor reaches the
job, so gear such as a water scooter stays in hand on the way, and what it replaced goes back afterwards.

A drafted sailor's leftover harvest goes into their backpack when the job ends. A pick up order by a sailor
with full hands puts the item straight into the backpack instead of dropping what they hold. When any other job,
such as stowing or eating, has a sailor pick something up, what they hold goes into the backpack first. All of
this happens only when the backpack takes that kind of item and has room. Otherwise the game's usual behaviour
applies.
Harvest and salvage by a sailor already holding something else, such as food, go into the backpack too,
where the game would leave them on the ground.

Turn these off with "Swap in a tool from the backpack when harvesting" and "Put harvest and pickups in the
backpack" in the mod's settings. Both are on by default.

## Harvest orders survive interruptions

A harvest or mining order stays on its target when the sailor is called away, to sleep, eat, refill their
tank, follow a move or another order, or on being drafted. The work done so far is kept, and the order goes
back to the crew, so any free sailor, or the same one later, picks it up where it was left. A drafted sailor
whose hands and backpack are full also leaves the order for others. It ends only when the target is fully
harvested or gone, or when the player stops it, with Stop or the cancel orders cursor.

Turn this off with "Keep a harvest order when the sailor is called away" in the mod's settings. It is on by
default. With it off, the game's own rule applies: a sailor called away drops the order and its progress.

## Stow nearby items in one trip

A sailor on a stow order, from the Stow ship items button or the stow box, gathers the other ordered items
within 10 tiles of walking, the game's own gather reach, before heading to storage. An item further off than
that is gathered too when it is nearer to the sailor than to storage, as fetching it later would be the longer way. More of the kind in hand joins the hand stack. Anything
else goes into the belt and backpack, and is stowed straight after the item in hand, each where the game would
put it. The 10 tiles are measured again after every pickup, from where the sailor then stands, and along the
route they would walk or swim, so an item behind a wall does not count. Of the items in reach the sailor takes
the one farthest from storage first and works back, so none is left just out of reach behind them.

In the water and on the seabed the sailor clears a 5x5 tile box at a time instead. The first box is around the
first item they pick up; they take the nearest item in the box, then the next nearest, until it is empty. Then
they swim to the nearest ordered item within 10 tiles and clear a box around it, and so on, until nothing is
left in reach or their hand and packs are full, when they head to storage. So a dive works steadily through
one area rather than crossing back and forth.

A sailor with no pack, a full pack, or an item no pack takes still gathers the kind in hand, and fetches the
rest one at a time as before. If the order is cancelled or the sailor is called away, what they packed is put
down where they stand.

Once the order's own items are stowed, the sailor also stows the harvest and salvage already in their belt and
backpack, one item after another. A sailor with no job left to do does the same without an order, so the haul
from a dive puts itself away. While there is ore left to mine or a wreck left to salvage they carry on until
they have no room left, stow, and go back for the rest. Raw materials in a pack, and whatever a stow order
gathered into it, are put away the same way. Tools, weapons and diving gear always stay. Harvest that joins a
stack already in the pack, such as kelp onto carried kelp, makes the whole stack haul. If the sailor is called
away, the rest stays in the pack and is stowed later.

Three settings choose what else the crew keep in their packs, all on by default: "Crew keep food in their
packs", "Crew keep bandages and medicine in their packs" and "Crew keep ammunition and repair kits in their
packs". Turn one off and that kind is put away with the rest. Food that was harvested is always put away. A
stow order does not gather an item into a pack where it would join a stack the sailor keeps, such as a fish
onto their rations. That item is carried to storage by hand instead.

A sailor with an empty Food slot puts one fresh food in it, from food they hold while idle or from food they
are about to stow out of a pack. With "Crew keep food in their packs" off, an idle sailor also stows the food
left in their hand.

Right-click an item in a belt or backpack and choose Stow to have the sailor put it away now. Right-click the
belt or backpack itself and choose Stow contents to have them put away everything in it they do not keep. Both
replace what the sailor is doing. A tool in hand goes into a pack first, and both are greyed out when no pack
has room for it.

Turn this off with "Gather nearby stow items in one trip" in the mod's settings. It is on by default. With it
off, the game's own rule applies: the kind in hand only, on the vessel only, within 10 tiles in a straight line,
and Stow contents is not offered. Stow on a single item always works.

## Belt and backpack

Sailors get a Belt slot beside their pack slot, so they can wear a mining belt and a backpack, such as a
duffel bag, at the same time. The mining belt also takes coal. Harvest, pickups and stashed items try the belt
first, then the backpack, then the game's usual behaviour. The inventory panel shows the belt in its own row.

Turn this off with "Wear a mining belt and a backpack together" in the mod's settings. It is on by default
and applies after a restart. With it off, a sailor wearing both drops the mining belt at their feet, with its
contents, when the game loads.

## Harvest in explored fog

Things in fog the crew has already explored can be right-clicked, so a dead fish, an item or an ore vein seen
faintly through the fog can be ordered harvested or picked up before it comes back into view, and a live fish
attacked. The harvest, attack, salvage and stow cursors take them too. They get no hover outline or tooltip,
just as the game draws them. Anything in an area never explored stays hidden, and a right-click there moves
the crew as before.

Turn this off with "Order things in explored fog" in the mod's settings. It is on by default.

## Refuel fills a generator

A Refuel order on a steam generator, diesel generator or reactor now carries on until every fuel slot is full.
In the game one order is one pile of fuel, so filling a generator takes an order per pile. Here the same sailor
fetches the next pile as soon as one is loaded, until the generator is full or no fuel is left in reach. A
running generator calls for fuel by itself once it is burning its last unit, and is then filled the same way.
One that has already gone out does not call, as in the game: order Refuel. Stop the delivery to end it early.
Which fuels are fetched is still set by the generator's own fuel filter.

Turn this off with "Refuel fills a generator to the top" in the mod's settings. It is on by default.

## Refuelling other bases

A reactor or lantern in another base that runs out of fuel no longer calls your crew over to refuel it from
anywhere on the map. The game offers them that work by mistake, and offers it again when it is stopped. Your crew
still do it when you order it.

## Requirements

This is a code mod, so it needs the [TorpediaML](https://github.com/TorpediaML/TorpediaML) mod loader. Install
TorpediaML first and start the game with `TorpediaML.exe`. Started through `Torpedia.exe` alone, the game
cannot load this mod.

## Install

Extract the `Tweakz` folder into `Documents\My Games\Torpedia\Mods`, not the game folder. The result must be
`Documents\My Games\Torpedia\Mods\Tweakz\mod.toml`. Start the game with `TorpediaML.exe` and enable Torpedia
Tweakz in the mod list.

## Licence

[MIT](LICENSE)
