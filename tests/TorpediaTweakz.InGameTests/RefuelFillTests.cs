namespace TorpediaTweakz.InGameTests;

[RequiresGame]
[NotInParallel]
[ClassDataSource<GameSession>(Shared = SharedType.PerTestSession)]
public sealed class RefuelFillTests(GameSession game)
{
    private const int _fillSeconds = 40;

    // Long enough at the test's game speed for a sailor to bring several more piles.
    private const int _watchMs = 10000;

    [Test]
    public async Task One_refuel_order_fills_every_slot_from_small_piles()
    {
        await Start(fill: true);
        await game.Ask("tweakzrefuel", "refuel: True");
        await game.WaitForGenerator("free=0 inbound=False", _fillSeconds);
    }

    [Test]
    public async Task A_generator_that_asks_for_fuel_on_its_last_unit_is_filled()
    {
        await Start(fill: true);
        await game.Ask("tweakzlastunit", "last unit: True");
        // It burns while it is being filled, so a unit or two may be gone by the time the last pile lands.
        await game.WaitForGenerator("free=[0-2] ", _fillSeconds);
    }

    [Test]
    public async Task With_the_setting_off_one_order_brings_one_pile()
    {
        await Start(fill: false);
        await game.Ask("tweakzrefuel", "refuel: True");
        await game.WaitForGenerator("fuel=3 .*inbound=False", _fillSeconds);
        await Task.Delay(_watchMs);
        await game.Ask("tweakzgenerator", "generator: .*fuel=3 .*inbound=False");
    }

    [Test]
    public async Task Stopping_a_delivery_ends_the_refuelling()
    {
        await Start(fill: true);
        await game.Ask("tweakzrefuel", "refuel: True");
        await game.WaitForGenerator("fuel=[1-9]", _fillSeconds);
        await game.Ask("tweakzstop", "stop: True");
        string fuel = (await game.Ask("tweakzgenerator", @"generator: .*fuel=(\d+) .*inbound=False")).Groups[1].Value;
        await Task.Delay(_watchMs);
        await game.Ask("tweakzgenerator", $"generator: .*fuel={fuel} .*free=[1-9].*inbound=False");
    }

    private async Task Start(bool fill)
    {
        await game.Load(GameSession.World);
        await game.Ask("timescale 4", "timescale 4");
        await game.Ask($"tweakzfill {fill}", $"fill: {fill}");
        await game.Ask("tweakzgenerator", "generator: on=False fuel=0 .*inbound=False");
    }
}
