using TombLib.LevelData.Compilers;

namespace TombLib.Tests;

/// <summary>
/// With aggressive floordata packing, sectors whose floordata sequences are equal share one floordata entry. Two
/// sequences may share an entry only when both their floordata and their plugin entries are equal, never because their
/// hash codes match.
/// </summary>
[TestClass]
public class FloordataSequenceTests
{
    [TestMethod]
    public void SequencesWithEqualHashCodesAreDifferentKeys()
    {
        var random = new Random(2468);
        var seen = new Dictionary<int, LevelCompilerClassicTR.FloordataSequence>();

        for (int i = 0; i < 4_000_000; i++)
        {
            var sequence = new LevelCompilerClassicTR.FloordataSequence();
            sequence.AddRange([(ushort)random.Next(0, 0x10000), (ushort)random.Next(0, 0x10000)]);
            sequence.AddPlugin((byte)random.Next(0, 0x100));

            if (!seen.TryGetValue(sequence.GetHashCode(), out var earlier))
            {
                seen.Add(sequence.GetHashCode(), sequence);
                continue;
            }

            var entries = new Dictionary<LevelCompilerClassicTR.FloordataSequence, ushort> { [earlier] = 1 };

            Assert.IsFalse(earlier.Equals(sequence));
            Assert.IsFalse(entries.ContainsKey(sequence));
            return;
        }

        Assert.Fail("No two sequences with equal hash codes were found.");
    }

    [TestMethod]
    public void SequencesWithEqualEntriesAreOneKey()
    {
        var entries = new Dictionary<LevelCompilerClassicTR.FloordataSequence, ushort> { [Create([0x8001, 5], [0, 0])] = 1 };

        Assert.IsTrue(entries.ContainsKey(Create([0x8001, 5], [0, 0])));
        Assert.IsFalse(entries.ContainsKey(Create([0x8001, 5], [0, 1])), "Other plugin entries are another sequence.");
        Assert.IsFalse(entries.ContainsKey(Create([0x8001, 6], [0, 0])), "Other floordata is another sequence.");
    }

    [TestMethod]
    public void PluginEntriesDoNotRunIntoTheFloordata()
    {
        var split = Create([1, 2], [3]);
        var joined = Create([1, 2, 3], []);

        Assert.IsFalse(split.Equals(joined));
    }

    private static LevelCompilerClassicTR.FloordataSequence Create(List<ushort> floordata, List<byte> plugins)
    {
        var sequence = new LevelCompilerClassicTR.FloordataSequence();
        sequence.AddRange(floordata);
        sequence.AddPluginRange(plugins);
        return sequence;
    }
}
