namespace TombIDE.Fixtures;

/// <summary>
/// The engine ids of the rewrite (plan section 2): TR1 and TR1X are one engine, <c>tr1x</c>. The legacy code knows them as <c>TRVersion.Game</c> values;
/// the tests that run against the legacy code map those values to these strings in one place, so that the expected results are the same for both.
/// </summary>
public static class EngineIds
{
	public const string Ten = "ten";
	public const string Trle = "trle";
	public const string Trng = "trng";
	public const string Tr1x = "tr1x";
	public const string Tr2x = "tr2x";
	public const string Tr3x = "tr3x";
	public const string Tr2Main = "tr2main";
	public const string Tomb3 = "tomb3";

	/// <summary>All eight engines that a project can run on.</summary>
	public static readonly IReadOnlyList<string> All = [Ten, Trle, Trng, Tr1x, Tr2x, Tr3x, Tr2Main, Tomb3];
}
