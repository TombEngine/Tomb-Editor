namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The text of a slot, which extensions write into files.
/// </summary>
[TestClass]
public sealed class WadSlotTests
{
    [TestMethod]
    [DataRow(WadObjectKind.Moveable, 0u, "moveable:0")]
    [DataRow(WadObjectKind.Static, 5u, "static:5")]
    [DataRow(WadObjectKind.SpriteSequence, uint.MaxValue, "spriteSequence:4294967295")]
    public void ASlotIsReadFromTheTextThatItWrites(WadObjectKind kind, uint number, string text)
    {
        var slot = new WadSlot(kind, number);

        Assert.AreEqual(text, slot.ToString());
        Assert.IsTrue(WadSlot.TryParse(text, out WadSlot read) && WadSlot.TryParse(text.ToUpperInvariant(), out WadSlot upper) && upper == read);
        Assert.AreEqual(slot, read);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("moveable")]
    [DataRow("moveable:")]
    [DataRow("moveable:-1")]
    [DataRow("moveable: 1")]
    [DataRow("moveable:4294967296")]
    [DataRow("0:5")]
    [DataRow("room:5")]
    [DataRow("static:5:6")]
    public void AnotherTextIsNoSlot(string? text)
    {
        Assert.IsFalse(WadSlot.TryParse(text, out WadSlot slot));
        Assert.AreEqual(default, slot);
    }
}
