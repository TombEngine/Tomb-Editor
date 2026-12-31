using TombLib.LevelData.RoomEnvironment;

namespace TombLib.Tests.LevelData.RoomEnvironment;

/// <summary>The tags of a room, as the room options panel stores them.</summary>
[TestClass]
public class RoomTagsTests
{
    [TestMethod]
    public void TagsAreTheWordsOfTheText_InLowerCase()
    {
        CollectionAssert.AreEqual(new[] { "dark", "cave" }, RoomTags.Parse("  Dark\tCAVE ").ToArray());
        Assert.AreEqual(0, RoomTags.Parse(null).Count);
    }

    [TestMethod]
    [DataRow("cave dark", "cave", true, true)]
    [DataRow("cave dark", "dark cave", true, true)]
    [DataRow("cave", "dark cave", true, false)]
    [DataRow("cave", "dark cave", false, true)]
    [DataRow("cave", "wet", false, false)]
    [DataRow("", "cave", false, false)]
    [DataRow("cave", "cave cave", true, false, DisplayName = "A tag that is named twice is wanted twice")]
    public void ASearchWantsAllTagsOrOne(string roomTags, string wanted, bool all, bool matches)
        => Assert.AreEqual(matches, RoomTags.Match(RoomTags.Parse(roomTags), RoomTags.Parse(wanted), all));
}
