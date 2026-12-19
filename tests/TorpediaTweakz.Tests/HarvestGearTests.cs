namespace TorpediaTweakz.Tests;

public sealed class HarvestGearTests
{
    [Test]
    public async Task Fastest_picks_the_quickest_tool_that_beats_the_one_in_hand()
    {
        await Assert.That(HarvestGear.Fastest([2f, 3f, 1.5f], 1f)).IsEqualTo(1);
    }

    [Test]
    public async Task Fastest_keeps_the_hand_tool_when_nothing_in_the_pack_is_quicker()
    {
        await Assert.That(HarvestGear.Fastest([2f, 1.5f], 2f)).IsEqualTo(-1);
    }

    [Test]
    public async Task Fastest_finds_nothing_in_an_empty_pack()
    {
        await Assert.That(HarvestGear.Fastest([], 1f)).IsEqualTo(-1);
    }
}
