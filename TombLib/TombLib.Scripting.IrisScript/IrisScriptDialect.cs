namespace TombLib.Scripting.IrisScript;

/// <summary>
/// Names the dialect of IrisScript a binding uses.
/// </summary>
public enum IrisScriptDialect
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
