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

    [Test]
    public async Task Nearest_picks_the_shortest_walk_within_reach()
    {
        float[] walks = [6f, 2f, 4f];
        await Assert.That(StowSweep.Nearest([5f, 2f, 3f], i => walks[i], 10f)).IsEqualTo(1);
    }

    [Test]
    public async Task Nearest_prefers_a_shorter_walk_over_a_shorter_straight_line()
    {
        float[] walks = [9f, 3f];
        await Assert.That(StowSweep.Nearest([1f, 3f], i => walks[i], 10f)).IsEqualTo(1);
    }

    [Test]
    public async Task Nearest_finds_nothing_past_the_reach_or_without_a_route()
    {
        float[] walks = [10.5f, -1f];
        await Assert.That(StowSweep.Nearest([4f, 2f], i => walks[i], 10f)).IsEqualTo(-1);
    }

    [Test]
    public async Task Nearest_does_not_walk_to_an_item_past_the_reach_or_that_cannot_beat_the_best_so_far()
    {
        List<int> walked = [];
        StowSweep.Nearest([2f, 11f, 4f], i => { walked.Add(i); return 2f; }, 10f);
        await Assert.That(walked).IsEquivalentTo([0]);
    }

    [Test]
    [Arguments(2, -2, true)]
    [Arguments(-2, 2, true)]
    [Arguments(3, 0, false)]
    [Arguments(0, -3, false)]
    public async Task InBox_is_a_5x5_box_round_the_anchor(int dx, int dy, bool inside)
    {
        int x = 10, y = -4;
        int cx = x + dx, cy = y + dy;
        await Assert.That(StowSweep.InBox(new LocalGridCoord(in x, in y), new LocalGridCoord(in cx, in cy))).IsEqualTo(inside);
    }

    [Test]
    [Arguments(true, true, true, true)]
    [Arguments(true, false, false, true)]
    [Arguments(true, false, true, false)]
    [Arguments(false, true, false, false)]
    public async Task Cargo_is_stowable_haul_or_what_the_sailor_does_not_keep(bool stowable, bool haul, bool kept, bool cargo)
    {
        await Assert.That(StowSweep.Cargo(stowable, haul, kept)).IsEqualTo(cargo);
    }
}
