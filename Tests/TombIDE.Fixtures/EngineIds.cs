namespace TombIDE.Fixtures;

/// <summary>
/// The engine ids: TR1 and TR1X are one engine, <c>tr1x</c>. The legacy code knew them as <c>TRVersion.Game</c> values.
/// </summary>
public static class EngineIds
{
	public const string Ten = "ten";
	public const string Trle = "trle";
	public const string Trng = "trng";
	public const string Trngce = "trngce";
	public const string Tr1x = "tr1x";
	public const string Tr2x = "tr2x";
	public const string Tr3x = "tr3x";
	public const string Tr2Main = "tr2main";
	public const string Tomb3 = "tomb3";

	/// <summary>All engines that a project can run on.</summary>
	public static readonly IReadOnlyList<string> All = [Ten, Trle, Trng, Trngce, Tr1x, Tr2x, Tr3x, Tr2Main, Tomb3];
}
