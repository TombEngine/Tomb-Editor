using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// The ids of the built-in engines. A project stores the id as a string, so the ids never change once a release has shipped.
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

	/// <summary>All built-in engine ids.</summary>
	public static readonly IReadOnlyList<string> All = [Ten, Trle, Trng, Trngce, Tr1x, Tr2x, Tr3x, Tr2Main, Tomb3];
}
