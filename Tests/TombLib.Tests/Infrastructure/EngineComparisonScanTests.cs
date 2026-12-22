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
    [DataRow("version is TRVersion.Game.TR4", 1, "a test for one engine, which the syntax reads as a test for a type")]
    [DataRow("!(version is Game.TR4) || version is TombLib.LevelData.TRVersion.Game.TR5 ? 1 : 2", 2, "each test for one engine inside a condition")]
    [DataRow("version.Native() is Game.TR4", 1, "a test of the native engine")]
    [DataRow("version is not (TRVersion.Game.TR3 or TRVersion.Game.TR4)", 1, "a test for several engines")]
    [DataRow("version switch { Game.TR1 or Game.TR2 => 1, > Game.TR4 => 2, _ => 3 }", 2, "the arms that name an engine")]
    [DataRow("version.IsNG() || level.IsTombEngine || (level?.IsTRX ?? false)", 3, "a group of engines")]
    [DataRow("settings is { GameVersion: TRVersion.Game.TombEngine }", 1, "an engine in a property pattern")]
    [DataRow("level is { IsTombEngine: true, Settings.GameVersion: Game.TR4 or Game.TR5 }", 2, "a group and engines in a property pattern")]
    [DataRow("room is { Level.IsTRX: true }", 1, "a group behind a member of a property pattern")]
    [DataRow("(version, option) is (Game.TR4, true)", 1, "an engine in a tuple pattern")]
    [DataRow("(version, option) switch { (Game.TR4, true) => 1, (_, false) => 2, _ => 3 }", 1, "an arm with an engine in a tuple pattern")]
    [DataRow("version.Equals(Game.TR4) || Game.TR5.Equals(version)", 2, "the equality method, from both sides")]
    [DataRow("Equals(version, Game.TR4)", 1, "the equality method without a receiver")]
    [DataRow("version.CompareTo(Game.TR4) >= 0", 1, "the comparing method")]
    [DataRow("new[] { Game.TR4, Game.TR5 }.Contains(version)", 1, "a list of engines")]
    [DataRow("new HashSet<TRVersion.Game> { Game.TR4 }.Contains(version) || ((Game[])[Game.TR1, Game.TR2]).Contains(version)", 2, "a set and a collection expression of engines")]
    [DataRow("engines.Contains(Game.TR4)", 1, "whether an engine is in a list")]
    [DataRow("engines.IndexOf(Game.TR4) >= 0 || Array.IndexOf(engines, Game.TR5) >= 0", 2, "the place of an engine in a list")]
    [DataRow("names.ContainsKey(Game.TR4)", 1, "whether a table has an engine")]
    [DataRow("new Dictionary<TRVersion.Game, int> { [Game.TR4] = 1, [Game.TR5] = 2 }[version]", 2, "the entries of a table by engine")]
    [DataRow("new Dictionary<TRVersion.Game, int> { { Game.TR4, 1 }, { Game.TR5, 2 } }", 2, "the entries of a table by engine in the older form")]
    [DataRow("settings.GameVersion.UsesMainSfx()", 1, "the question of the samples")]
    [DataRow("spec == EngineSpec.Of(Game.TR4) || EngineSpec.OfOrUnknown(Game.TR5) == spec", 2, "a comparison of specs")]
    [DataRow("new Dictionary<string, TRVersion.Game> { [\"TR4\"] = Game.TR4, { \"TR5\", Game.TR5 } }", 0, "a table that gives an engine")]
    [DataRow("EngineSpec.Of(Game.TombEngine).Textures.FootStepSounds.Contains(sound)", 0, "a question to the spec of an engine")]
    [DataRow("new Row(Game.TR4) { Engines = [Game.TR5] }", 0, "engines that are data")]
    [DataRow("version == other.GameVersion", 0, "whether two versions are the same")]
    [DataRow("Names.Of(TRVersion.Game.TR4) == name", 0, "an engine that is an argument")]
    [DataRow("version is TRVersion.Game || engine is Rows.TR4", 0, "a test for a type")]
    [DataRow("version ?? TRVersion.Game.TR4", 0, "a default")]
    [DataRow("version switch { 1 => TRVersion.Game.TR1, _ => TRVersion.Game.TR2 }", 0, "an engine that is an answer")]
    [DataRow("names[version.Native()]", 0, "a table that is read by the native engine")]
    [DataRow("nameof(IsTombEngine) + \"version == TRVersion.Game.TR4\" /* version == TRVersion.Game.TR4 */", 0, "a name, a text and a comment")]
    public void AComparisonOfTheGameVersionIsCounted(string expression, int expected, string what)
        => Assert.AreEqual(expected, EngineComparisonScan.FindLines("class C { object M() => " + expression + "; }").Count, what);

    [TestMethod]
    public void EachPlaceIsGivenByItsLine()
        => CollectionAssert.AreEqual(new[] { 2, 2, 4 }, EngineComparisonScan.FindLines("class C {\nbool M() => version.IsNG() || version.IsTRX();\n\nbool N() => version\n== Game.TR4; }").ToArray());

    [TestMethod]
    public void EachCaseOfASwitchThatNamesAnEngineIsCounted()
        => Assert.AreEqual(2, EngineComparisonScan.FindLines("class C { void M() { switch (version.Native()) { case TRVersion.Game.TR1: case TRVersion.Game.TR2: break; default: break; } } }").Count);
}
