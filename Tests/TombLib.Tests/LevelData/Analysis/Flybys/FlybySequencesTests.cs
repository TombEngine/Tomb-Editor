using TombLib.LevelData;
using TombLib.LevelData.Analysis.Flybys;

namespace TombLib.Tests.LevelData.Analysis.Flybys;

[TestClass]
public class FlybySequencesTests
{
    [TestMethod]
    public void TheCamerasOfASequenceAreOrderedByNumber_WithTheDuplicateAndMissingNumbers()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room room = level.ExistingRooms.First();

        foreach ((ushort sequence, ushort number) in new (ushort, ushort)[] { (1, 3), (1, 0), (1, 3), (2, 0) })
            room.AddObject(level, new FlybyCameraInstance { Sequence = sequence, Number = number });

        IReadOnlyList<FlybySequence> sequences = FlybySequences.Of(level);

        CollectionAssert.AreEqual(new[] { 1, 2 }, sequences.Select(static found => found.Sequence).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 3, 3 }, sequences[0].Cameras.Select(static camera => (int)camera.Number).ToArray());
        CollectionAssert.AreEqual(new[] { 3 }, sequences[0].DuplicateNumbers.ToArray());
        CollectionAssert.AreEqual(new[] { 1, 2 }, sequences[0].MissingNumbers.ToArray());
        Assert.AreEqual(4, FlybySequences.NextNumber(level, 1));
        Assert.AreEqual(0, FlybySequences.NextNumber(level, 7), "A new sequence starts at 0.");
    }
}
