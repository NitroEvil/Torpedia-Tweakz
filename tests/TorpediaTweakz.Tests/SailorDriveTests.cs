namespace TorpediaTweakz.Tests;

public sealed class SailorDriveTests
{
    [Test]
    [Arguments(true, false, false, false, 0, 1)]
    [Arguments(false, true, false, false, 0, -1)]
    [Arguments(false, false, true, false, -1, 0)]
    [Arguments(false, false, false, true, 1, 0)]
    [Arguments(true, false, false, true, 1, 1)]
    [Arguments(false, true, true, false, -1, -1)]
    [Arguments(true, true, false, false, 0, 0)]
    [Arguments(false, false, true, true, 0, 0)]
    [Arguments(false, false, false, false, 0, 0)]
    public async Task Direction_maps_held_keys_to_a_grid_step(bool up, bool down, bool left, bool right, int x, int y)
    {
        await Assert.That(SailorDrive.Direction(up, down, left, right)).IsEqualTo((x, y));
    }

    [Test]
    public async Task Drives_a_drafted_player_sailor_selected_alone()
    {
        await Assert.That(SailorDrive.Drives(drafted: true, playerControlled: true, groupCount: 0, operating: false)).IsTrue();
    }

    [Test]
    [Arguments(false, true, 0, false)]
    [Arguments(true, false, 0, false)]
    [Arguments(true, true, 2, false)]
    [Arguments(true, true, 0, true)]
    public async Task Drives_nobody_when_undrafted_not_the_players_grouped_or_operating(bool drafted, bool playerControlled, int groupCount, bool operating)
    {
        await Assert.That(SailorDrive.Drives(drafted, playerControlled, groupCount, operating)).IsFalse();
    }
}
