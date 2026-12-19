namespace TorpediaTweakz.Tests;

public sealed class BeltSlotTests
{
    [Test]
    public async Task FirstThatWorks_stops_at_the_belt_when_it_takes_the_item()
    {
        List<string> tried = [];
        bool stored = BeltSlot.FirstThatWorks("belt", "backpack", pack => { tried.Add(pack); return true; });
        await Assert.That(stored).IsTrue();
        await Assert.That(tried).IsEquivalentTo(["belt"]);
    }

    [Test]
    public async Task FirstThatWorks_spills_into_the_backpack_when_the_belt_refuses()
    {
        List<string> tried = [];
        bool stored = BeltSlot.FirstThatWorks("belt", "backpack", pack => { tried.Add(pack); return pack == "backpack"; });
        await Assert.That(stored).IsTrue();
        await Assert.That(tried).IsEquivalentTo(["belt", "backpack"]);
    }

    [Test]
    public async Task FirstThatWorks_fails_with_no_backpack_to_spill_into()
    {
        await Assert.That(BeltSlot.FirstThatWorks("belt", null, _ => false)).IsFalse();
    }
}
