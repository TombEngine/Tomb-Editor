using TombEditor.LevelBuild;

namespace TombEditor.Core.Tests.LevelBuild;

/// <summary>The time that a build took, in the words of its last line.</summary>
[TestClass]
public sealed class LevelCompilationTests
{
    [TestMethod]
    [DataRow(0.4, "0 ms")]
    [DataRow(999.0, "999 ms")]
    [DataRow(999.6, "1 s 0 ms")]
    [DataRow(59999.0, "59 s 999 ms")]
    [DataRow(60000.0, "1 min 0 s")]
    [DataRow(3599999.0, "59 min 59 s")]
    [DataRow(3661000.0, "1 h 1 min 1 s")]
    [DataRow(90061000.0, "25 h 1 min 1 s")]
    public void ADurationIsDescribedWithTheUnitsThatMatter(double milliseconds, string expected)
        => Assert.AreEqual(expected, LevelCompilation.Describe(TimeSpan.FromMilliseconds(milliseconds)));
}
