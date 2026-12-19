namespace TorpediaTweakz.Tests;

public sealed class CrewSelectionTests
{
    [Test]
    [Arguments(8f, 0f)]
    [Arguments(0f, -8f)]
    [Arguments(-6f, 6f)]
    public async Task IsDrag_is_true_once_the_mouse_has_moved_eight_pixels(float dx, float dy)
    {
        await Assert.That(CrewSelection.IsDrag(dx, dy)).IsTrue();
    }

    [Test]
    [Arguments(0f, 0f)]
    [Arguments(5f, 5f)]
    [Arguments(-7.9f, 0f)]
    public async Task IsDrag_is_false_for_a_click_that_wobbles(float dx, float dy)
    {
        await Assert.That(CrewSelection.IsDrag(dx, dy)).IsFalse();
    }

    [Test]
    [Arguments(0f, 0f, 10f, 10f)]
    [Arguments(10f, 10f, 0f, 0f)]
    [Arguments(0f, 10f, 10f, 0f)]
    [Arguments(10f, 0f, 0f, 10f)]
    public async Task Contains_takes_the_corners_in_any_order(float ax, float ay, float bx, float by)
    {
        await Assert.That(CrewSelection.Contains(ax, ay, bx, by, 5f, 5f)).IsTrue();
        await Assert.That(CrewSelection.Contains(ax, ay, bx, by, 10f, 0f)).IsTrue();
        await Assert.That(CrewSelection.Contains(ax, ay, bx, by, 11f, 5f)).IsFalse();
        await Assert.That(CrewSelection.Contains(ax, ay, bx, by, 5f, -1f)).IsFalse();
        await Assert.That(CrewSelection.Contains(ax, ay, bx, by, 5f, 11f)).IsFalse();
        await Assert.That(CrewSelection.Contains(ax, ay, bx, by, -1f, 5f)).IsFalse();
    }

    [Test]
    public async Task Offset_fans_group_members_out_to_distinct_cells_round_the_click()
    {
        int[] offsets = [.. Enumerable.Range(0, 7).Select(CrewSelection.Offset)];

        await Assert.That(offsets).IsEquivalentTo([0, 1, -1, 2, -2, 3, -3], CollectionOrdering.Matching);
    }
}
