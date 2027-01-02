namespace TorpediaTweakz.InGameTests;

/// <summary>
/// Makes the "Tweakz Refuel" world the other tests load: the Rag Tag Crew starter ship, its steam generator empty and
/// switched off, with more coal beside it than it holds, in piles of three.
/// </summary>
[RequiresGame]
[NotInParallel]
[ClassDataSource<GameSession>(Shared = SharedType.PerTestSession)]
public sealed class TestWorld(GameSession game)
{
    /// <summary>
    /// Run it alone: it needs the game at its main menu.
    /// </summary>
    [Test]
    [Explicit]
    public async Task Make_the_Tweakz_Refuel_world()
    {
        await game.Ask("new RagTagCrew", "arrived at", 60);
        await game.Ask("fillall", "generators full");
        await game.Ask("settanks 0", "generator");
        await game.Ask("tweakzcoal", "coal: placed");
        await game.WaitForGenerator("on=False fuel=0 .*inbound=False", 10);
        await game.Ask($"save {GameSession.World}", $"saved game '{GameSession.World.ToLowerInvariant()}'");
    }
}
