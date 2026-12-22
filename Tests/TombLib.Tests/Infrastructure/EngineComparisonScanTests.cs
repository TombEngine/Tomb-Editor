namespace TombLib.Tests.Infrastructure;

/// <summary>What <see cref="EngineComparisonScan"/> counts on sample sources, so that the ratchet over the working tree measures what it says.</summary>
[TestClass]
public sealed class EngineComparisonScanTests
{
    [TestMethod]
    [DataRow("version == TRVersion.Game.TR4", 1, "a comparison with an engine")]
    [DataRow("version >= Game.TR3 && version != Game.TombEngine", 2, "each comparison of a condition")]
    [DataRow("version.Native() <= TRVersion.Game.TR2", 1, "the native engine on one side and an engine on the other")]
    [DataRow("wad.GameVersion.Native() != level?.GameVersion.Native()", 1, "two native engines")]
    [DataRow("version is not (TRVersion.Game.TR3 or TRVersion.Game.TR4)", 1, "a test for several engines")]
    [DataRow("version switch { Game.TR1 or Game.TR2 => 1, > Game.TR4 => 2, _ => 3 }", 2, "the arms that name an engine")]
    [DataRow("version.IsNG() || level.IsTombEngine || (level?.IsTRX ?? false)", 3, "a group of engines")]
    [DataRow("version == other.GameVersion", 0, "whether two versions are the same")]
    [DataRow("Names.Of(TRVersion.Game.TR4) == name", 0, "an engine that is an argument")]
    [DataRow("version ?? TRVersion.Game.TR4", 0, "a default")]
    [DataRow("version switch { 1 => TRVersion.Game.TR1, _ => TRVersion.Game.TR2 }", 0, "an engine that is an answer")]
    [DataRow("names[version.Native()]", 0, "a table that is read by the native engine")]
    [DataRow("nameof(IsTombEngine) + \"version == TRVersion.Game.TR4\" /* version == TRVersion.Game.TR4 */", 0, "a name, a text and a comment")]
    public void AComparisonOfTheGameVersionIsCounted(string expression, int expected, string what)
        => Assert.AreEqual(expected, EngineComparisonScan.Count("class C { object M() => " + expression + "; }"), what);

    [TestMethod]
    public void EachCaseOfASwitchThatNamesAnEngineIsCounted()
        => Assert.AreEqual(2, EngineComparisonScan.Count("class C { void M() { switch (version.Native()) { case TRVersion.Game.TR1: case TRVersion.Game.TR2: break; default: break; } } }"));
}
