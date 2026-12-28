using TombEditor.Extensions;
using TombEditor.Undo;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The notes of what happened to a level.
/// </summary>
[TestClass]
public sealed class LevelHistoryLogTests
{
    [TestMethod]
    public void TheNotesKeepTheOrderAndTheTime_AndOnlyTheNewestThousand()
    {
        var log = new LevelHistoryLog();
        DateTimeOffset before = DateTimeOffset.Now;

        for (int i = 0; i <= 1000; i++)
            log.Add(LevelHistoryKind.Changed, "Step " + i);

        IReadOnlyList<LevelHistoryEntry> entries = log.GetEntries();

        Assert.AreEqual((1000, "Step 1", "Step 1000"), (entries.Count, entries[0].Title, entries[^1].Title));
        Assert.IsTrue(entries[0].Time >= before && entries[^1].Time >= entries[0].Time);
    }
}
