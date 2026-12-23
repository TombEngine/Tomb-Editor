using TombLib.LevelData;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// The engines of the tests, named the way the hosting contract names them. The tests build their projects by game (the harness takes a <see cref="TRVersion.Game"/>), and the contract
/// carries an engine id and a script profile id, so this table is the test host's version of what the old TombIDE and the new one each know about their engines.
/// </summary>
internal static class TestEngines
{
	/// <summary>Gets the id of the engine of a game.</summary>
	/// <param name="game">The game.</param>
	/// <returns>The id.</returns>
	public static string IdOf(TRVersion.Game game)
		=> game switch
		{
			TRVersion.Game.TombEngine => "ten",
			TRVersion.Game.TR4 => "trle",
			TRVersion.Game.TRNG => "trng",
			TRVersion.Game.TRNGCE => "trngce",
			TRVersion.Game.TR1 or TRVersion.Game.TR1X => "tr1x",
			TRVersion.Game.TR2X => "tr2x",
			TRVersion.Game.TR3X => "tr3x",
			TRVersion.Game.TR2 => "tr2main",
			TRVersion.Game.TR3 => "tomb3",
			_ => game.ToString().ToLowerInvariant()
		};

	/// <summary>Gets the id of the script profile of a game.</summary>
	/// <param name="game">The game.</param>
	/// <returns>The profile id; <c>plain</c> for a game without scripts.</returns>
	public static string ProfileOf(TRVersion.Game game)
		=> game switch
		{
			TRVersion.Game.TombEngine => "ten",
			TRVersion.Game.TR4 => "tr4",
			TRVersion.Game.TRNG => "trng",
			TRVersion.Game.TRNGCE => "trngce",
			TRVersion.Game.TR2 => "tr2",
			TRVersion.Game.TR3 => "tr3",
			TRVersion.Game.TR1 or TRVersion.Game.TR1X or TRVersion.Game.TR2X or TRVersion.Game.TR3X => "trx",
			_ => "plain"
		};
}
