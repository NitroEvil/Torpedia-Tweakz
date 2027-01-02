namespace TorpediaTweakz.Tests;

public sealed class RefuelFillTests
{
    [Test]
    [Arguments(false, false, DisplayName = "The player's order on their own vessel")]
    [Arguments(false, true, DisplayName = "The generator's own request on the player's vessel")]
    [Arguments(true, false, DisplayName = "The player's order on another base")]
    public async Task Player_crew_carry_on_refuelling(bool toOtherBase, bool automatic)
    {
        await Assert.That(RefuelFill.Continues(playerCrew: true, toOtherBase, automatic)).IsTrue();
    }

    [Test]
    [Arguments(false, false, true, DisplayName = "Someone who is not player crew is left to the game")]
    [Arguments(true, true, true, DisplayName = "Another base's own request is not carried on")]
    public async Task Leaves_other_deliveries_at_one(bool playerCrew, bool toOtherBase, bool automatic)
    {
        await Assert.That(RefuelFill.Continues(playerCrew, toOtherBase, automatic)).IsFalse();
    }
}
