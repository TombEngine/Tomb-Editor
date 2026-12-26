using TombEditor.Rooms;

namespace TombEditor.Tests.Rooms;

[TestClass]
public sealed class RoomCopyNameTests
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
        => Assert.AreEqual(copy, RoomCopyName.Of(name));
}
