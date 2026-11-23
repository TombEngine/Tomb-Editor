using TombIDE.Shared.NewStructure;
using TombIDE.Shared.SharedClasses;
using TombLib.LevelData;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// The gate of the level script generation of the level forms (phase 6 review #3, phase 7 review #1): the TRX games register a new level in their game flow file, so
/// their forms offer the option. TombIDE has no project of the original Tomb Raider 1: a TR1X project reports the game version TR1, so the tests use the real project
/// types, which a stand-in with a game version that no project reports would hide.
/// </summary>
[TestClass]
public class ScriptGenerationGateTests
{
	private const string Root = @"C:\Projects\Game";

	public static IEnumerable<object[]> Projects()
	{
		yield return [new TR1XGameProject("Game", Root, Root + @"\Levels"), true, 57];
		yield return [new TR2XGameProject("Game", Root, Root + @"\Levels"), true, 29];
		yield return [new TR3XGameProject("Game", Root, Root + @"\Levels"), true, 34];
		yield return [new TR2GameProject("Game", Root, Root + @"\Levels", Root + @"\Script"), false, 33];
		yield return [new TR3GameProject("Game", Root, Root + @"\Levels", Root + @"\Script"), false, 28];
	}

	[TestMethod]
	[DynamicData(nameof(Projects), DynamicDataSourceType.Method)]
	public void TheOptionIsOffered_ForEveryProjectThatHasAScriptToWriteTo_AndTheTrxGamesStartTheirMusicFromTheTemplate(IGameProject project, bool isTrx, int soundId)
	{
		Assert.IsTrue(GameVersionHelper.IsScriptGenerationSupported(project));
		Assert.AreEqual(isTrx, GameVersionHelper.IsTrxProject(project));
		Assert.AreEqual(soundId, GameVersionHelper.GetDefaultAmbientSoundId(project));
	}

	[TestMethod]
	public void ATr1xProject_ReportsTheGameVersionTr1_AndIsStillATrxProject()
	{
		var project = new TR1XGameProject("Game", Root, Root + @"\Levels");

		Assert.AreEqual(TRVersion.Game.TR1, project.GameVersion, "The identity of a TR1X project is the type, not the version.");
		Assert.IsTrue(GameVersionHelper.IsTrxProject(project));
		Assert.IsTrue(GameVersionHelper.IsScriptGenerationSupported(project));
	}

	[TestMethod]
	[DataRow(TRVersion.Game.TR4)]
	[DataRow(TRVersion.Game.TRNG)]
	[DataRow(TRVersion.Game.TombEngine)]
	public void TheClassicEngines_AreNoTrxProjects(TRVersion.Game game)
	{
		IGameProject project = game switch
		{
			TRVersion.Game.TR4 => new TR4GameProject("Game", Root, Root + @"\Levels", Root + @"\Script"),
			TRVersion.Game.TRNG => new TRNGGameProject("Game", Root, Root + @"\Levels", Root + @"\Script", null),
			_ => new TENGameProject("Game", Root, Root + @"\Levels")
		};

		Assert.IsFalse(GameVersionHelper.IsTrxProject(project));
		Assert.IsTrue(GameVersionHelper.IsScriptGenerationSupported(project));
	}
}
