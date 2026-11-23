using System.Reflection;
using TombIDE.Shared.NewStructure;
using TombIDE.Shared.SharedClasses;
using TombLib.LevelData;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// The gate of the level script generation of the level forms (phase 6 review #3): the TRX games register a new level in their game flow file, so their forms offer
/// the option; the original Tomb Raider 1 has no script.
/// </summary>
[TestClass]
public class ScriptGenerationGateTests
{
	private static IGameProject ProjectOf(TRVersion.Game game)
	{
		IGameProject project = DispatchProxy.Create<IGameProject, GameVersionProxy>();

		((GameVersionProxy)project).Game = game;

		return project;
	}

	[TestMethod]
	[DataRow(TRVersion.Game.TR1X, true)]
	[DataRow(TRVersion.Game.TR2X, true)]
	[DataRow(TRVersion.Game.TR3X, true)]
	[DataRow(TRVersion.Game.TR2, true)]
	[DataRow(TRVersion.Game.TR3, true)]
	[DataRow(TRVersion.Game.TR4, true)]
	[DataRow(TRVersion.Game.TRNG, true)]
	[DataRow(TRVersion.Game.TombEngine, true)]
	[DataRow(TRVersion.Game.TR1, false)]
	public void TheOptionIsOffered_ForEveryGameThatHasAScriptToWriteTo(TRVersion.Game game, bool expected)
		=> Assert.AreEqual(expected, GameVersionHelper.IsScriptGenerationSupported(ProjectOf(game)));

	[TestMethod]
	[DataRow(TRVersion.Game.TR1X, 57)]
	[DataRow(TRVersion.Game.TR2X, 29)]
	[DataRow(TRVersion.Game.TR3X, 34)]
	public void TheTrxGames_StartTheirMusicTrackFromTheTemplateOfTheEngine(TRVersion.Game game, int expected)
		=> Assert.AreEqual(expected, GameVersionHelper.GetDefaultAmbientSoundId(ProjectOf(game)));

	public class GameVersionProxy : DispatchProxy
	{
		public TRVersion.Game Game { get; set; }

		protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
			=> targetMethod?.Name == "get_GameVersion" ? Game : null;
	}
}
