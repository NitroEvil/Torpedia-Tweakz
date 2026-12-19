namespace TorpediaTweakz.Tests;

public sealed class StowSweepTests
{
    [Test]
    public async Task Farthest_picks_the_item_furthest_from_storage_within_reach()
    {
        await Assert.That(StowSweep.Farthest([5f, 9f, 7f], _ => 2f, 10f)).IsEqualTo(1);
    }

    [Test]
    public async Task Farthest_skips_an_item_that_is_a_long_walk_round_a_wall()
    {
        float[] walks = [12f, 2f];
        await Assert.That(StowSweep.Farthest([9f, 5f], i => walks[i], 10f)).IsEqualTo(1);
    }

    [Test]
    public async Task Farthest_finds_nothing_when_every_walk_is_too_long_or_has_no_route()
    {
        float[] walks = [10.5f, -1f];
        await Assert.That(StowSweep.Farthest([1f, 2f], i => walks[i], 10f)).IsEqualTo(-1);
    }

    [Test]
    public async Task Farthest_takes_a_walk_of_exactly_the_reach()
    {
        await Assert.That(StowSweep.Farthest([3f], _ => 10f, 10f)).IsEqualTo(0);
    }

    [Test]
    public async Task Farthest_goes_past_the_reach_for_an_item_nearer_the_sailor_than_storage()
    {
        await Assert.That(StowSweep.Farthest([42f], _ => 14f, 10f)).IsEqualTo(0);
    }

    [Test]
    public async Task Farthest_leaves_an_item_past_the_reach_that_is_nearer_storage()
    {
        await Assert.That(StowSweep.Farthest([5f], _ => 12f, 10f)).IsEqualTo(-1);
    }

    [Test]
    public async Task Farthest_does_not_walk_to_an_item_that_cannot_beat_the_best_so_far()
    {
        List<int> walked = [];
        StowSweep.Farthest([9f, 5f, 7f], i => { walked.Add(i); return 2f; }, 10f);
        await Assert.That(walked).IsEquivalentTo([0]);
    }
}
