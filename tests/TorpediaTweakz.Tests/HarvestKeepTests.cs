using Torpedia;

namespace TorpediaTweakz.Tests;

public sealed class HarvestKeepTests
{
    [Test]
    public async Task Keeps_an_order_cancelled_while_the_sailor_is_called_away()
    {
        await Assert.That(HarvestKeep.Keeps(true, true, TaskResult.Cancelled, true)).IsTrue();
    }

    [Test]
    public async Task Clears_every_order_with_the_setting_off()
    {
        await Assert.That(HarvestKeep.Keeps(false, true, TaskResult.Cancelled, true)).IsFalse();
    }

    [Test]
    public async Task Clears_an_order_the_player_stopped()
    {
        await Assert.That(HarvestKeep.Keeps(true, false, TaskResult.Cancelled, true)).IsFalse();
    }

    [Test]
    public async Task Clears_a_finished_harvest()
    {
        await Assert.That(HarvestKeep.Keeps(true, true, TaskResult.Finished, true)).IsFalse();
    }

    [Test]
    public async Task Clears_an_order_whose_target_is_gone()
    {
        await Assert.That(HarvestKeep.Keeps(true, true, TaskResult.Cancelled, false)).IsFalse();
    }
}
