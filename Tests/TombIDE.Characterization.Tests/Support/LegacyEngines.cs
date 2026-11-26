using TombIDE.Fixtures;
using TombIDE.Shared.NewStructure;
using TombLib.LevelData;

namespace TombIDE.Characterization.Tests.Support;

/// <summary>
/// The one place where the legacy engine value (<see cref="TRVersion.Game"/>) is turned into an engine id of the rewrite. TR1 and TR1X are one engine, <c>tr1x</c>
/// (plan section 2); the other values map one to one.
/// </summary>
internal static class LegacyEngines
{
	public static string IdOf(TRVersion.Game game) => game switch
	{
		TRVersion.Game.TombEngine => EngineIds.Ten,
		TRVersion.Game.TR4 => EngineIds.Trle,
		TRVersion.Game.TRNG => EngineIds.Trng,
		TRVersion.Game.TR1 or TRVersion.Game.TR1X => EngineIds.Tr1x,
		TRVersion.Game.TR2X => EngineIds.Tr2x,
		TRVersion.Game.TR3X => EngineIds.Tr3x,
		TRVersion.Game.TR2 => EngineIds.Tr2Main,
		TRVersion.Game.TR3 => EngineIds.Tomb3,
		_ => throw new NotSupportedException("No engine id for " + game)
	};

	public static string IdOf(IGameProject project)
		=> IdOf(project.GameVersion);
}
