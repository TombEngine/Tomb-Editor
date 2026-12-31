using TombEditor.Naming;

namespace TombEditor.Tests.Naming;

[TestClass]
public sealed class CopyNameTests
{
    [TestMethod]
    [DataRow("Hall", "Hall (copy)")]
    [DataRow("Hall (copy)", "Hall (copy 2)")]
    [DataRow("Hall (copy 2)", "Hall (copy 3)")]
    [DataRow("Hall (copy 9) of", "Hall (copy 10)", DisplayName = "What follows the suffix goes")]
    [DataRow("Hall (copy x)", "Hall (copy 2)", DisplayName = "No number counts as the first copy")]
    [DataRow("Hall (copying)", "Hall (copy 2)", DisplayName = "A word that begins with copy counts as the first copy")]
    [DataRow("Hall (copy", "Hall (copy)", DisplayName = "A suffix without its bracket starts over")]
    [DataRow("", " (copy)")]
    public void ACopyGetsTheNextNumber(string name, string copy)
        => Assert.AreEqual(copy, CopyName.Of(name));

    [TestMethod]
    [DataRow("Hall", "Hall (copy)", "")]
    [DataRow("Hall", "Hall (copy 2)", "Hall (copy)")]
    [DataRow("Hall", "Hall (copy 4)", "Hall (copy 3)|Hall (copy)|Hall (copy 2)")]
    [DataRow("Hall (copy)", "Hall (copy 3)", "Hall|Hall (copy 2)")]
    public void ACopyThatNeedsANameOfItsOwn_GetsTheNextFreeOne(string name, string copy, string taken)
        => Assert.AreEqual(copy, CopyName.Of(name, taken.Split('|').Contains));
}
