namespace TorpediaTweakz.Tests;

public sealed class ForeignSupplyTests
{
    [Test]
    public async Task Player_crew_leave_another_bases_refuelling_alone()
    {
        await Assert.That(ForeignSupply.Refuses(playerCrew: true, toOtherBase: true, automatic: true)).IsTrue();
    }

    [Test]
    [Arguments(false, true, true, DisplayName = "Someone who is not player crew is left to the game")]
    [Arguments(true, false, true, DisplayName = "Player crew refuel their own vessel")]
    [Arguments(true, true, false, DisplayName = "Player crew take a delivery the player ordered to another base")]
    public async Task Allows_other_deliveries(bool playerCrew, bool toOtherBase, bool automatic)
    {
        await Assert.That(ForeignSupply.Refuses(playerCrew, toOtherBase, automatic)).IsFalse();
    }
}
