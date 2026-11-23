namespace TombLib.Scripting.Wpf.Theming;

/// <summary>
/// A theme file that the catalog could not use, and where the fault is, for the options page to show instead of failing.
/// </summary>
/// <param name="File">The file with the fault, which is the included file when the fault lies there; a manifest or a package file also counts.</param>
/// <param name="Message">What is wrong.</param>
/// <param name="Line">The one-based line of the fault, or zero when it has none.</param>
/// <param name="Column">The one-based column of the fault, or zero when it has none.</param>
public sealed record ScriptThemeIssue(string File, string Message, int Line = 0, int Column = 0)
{
	/// <inheritdoc/>
	public override string ToString()
		=> Line > 0 ? $"{File}({Line},{Column}): {Message}" : $"{File}: {Message}";
}
