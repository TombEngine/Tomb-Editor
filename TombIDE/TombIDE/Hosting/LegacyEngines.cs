#nullable enable

using TombLib.LevelData;

namespace TombIDE.Hosting;

/// <summary>
/// The engines of the old TombIDE, named the way the Scripting Studio hosting contract names them (plan step 8.1): the contract carries an engine id and the id of the script profile of the engine
/// instead of <see cref="TRVersion.Game"/>, so the old project model, which still has the game enumeration, says in this one place which profile serves each game. The new TombIDE takes both from
/// the engine catalog of its Core.
/// </summary>
internal static class LegacyEngines
{
	private const string PlainProfile = "plain";

	/// <summary>
	/// Gets the id of the engine of a game: the id that a project of the new format stores (<c>ten</c>, <c>trng</c>, <c>tr1x</c>).
	/// </summary>
	/// <param name="game">The game of the project.</param>
	/// <returns>The id; the lower case name of the game for one that has no engine of its own.</returns>
	public static string GetEngineId(TRVersion.Game game)
		=> game switch
		{
			TRVersion.Game.TombEngine => "ten",
			TRVersion.Game.TR4 => "trle",
			TRVersion.Game.TRNG => "trng",
			TRVersion.Game.TR1 or TRVersion.Game.TR1X => "tr1x",
			TRVersion.Game.TR2X => "tr2x",
			TRVersion.Game.TR3X => "tr3x",
			TRVersion.Game.TR2 => "tr2main",
			TRVersion.Game.TR3 => "tomb3",
			_ => game.ToString().ToLowerInvariant()
		};

	/// <summary>
	/// Gets the id of the script profile of a game.
	/// </summary>
	/// <param name="game">The game of the project.</param>
	/// <returns>The profile id; <c>plain</c> for a game without scripts.</returns>
	public static string GetScriptProfileId(TRVersion.Game game)
		=> game switch
		{
			TRVersion.Game.TombEngine => "ten",
			TRVersion.Game.TR4 => "tr4",
			TRVersion.Game.TRNG => "trng",
			TRVersion.Game.TR2 => "tr2",
			TRVersion.Game.TR3 => "tr3",
			TRVersion.Game.TR1 or TRVersion.Game.TR1X or TRVersion.Game.TR2X or TRVersion.Game.TR3X => "trx",
			_ => PlainProfile
		};
}
