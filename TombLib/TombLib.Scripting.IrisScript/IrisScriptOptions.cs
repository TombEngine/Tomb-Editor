namespace TombLib.Scripting.IrisScript;

/// <summary>
/// The typed options of an IrisScript language binding.
/// </summary>
/// <param name="Dialect">The dialect of the script; the old commands only, or the old and the NG commands.</param>
/// <param name="ConstantsFile">
/// The <c>scripter_constants.txt</c> file the NG compiler reads, as a full path or a path relative to the program folder, or
/// <see langword="null"/> for the file that ships next to the compiler.
/// </param>
/// <param name="MainLanguage">
/// The language file whose <c>.dat</c> the compiler publishes (<c>English</c>), or <see langword="null"/> for the English file
/// when the script folder has one and otherwise the first language the script lists.
/// </param>
public sealed record IrisScriptOptions(
	IrisScriptDialect Dialect = IrisScriptDialect.Trng,
	string? ConstantsFile = null,
	string? MainLanguage = null);
