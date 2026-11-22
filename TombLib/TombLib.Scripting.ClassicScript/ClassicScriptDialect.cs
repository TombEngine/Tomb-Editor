namespace TombLib.Scripting.ClassicScript;

/// <summary>
/// Names the dialect of ClassicScript a binding uses.
/// </summary>
public enum ClassicScriptDialect
{
	/// <summary>
	/// The classic script of the original TR4 compiler: only the old commands.
	/// </summary>
	Tr4,

	/// <summary>
	/// The script of TRNG: the old commands plus the NG commands.
	/// </summary>
	Trng
}
