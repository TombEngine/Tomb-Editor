namespace TombIDE.Presentation.Shell.Notices;

/// <summary>
/// How much a notice matters (design U20): the icon of the frame, and of a status line, follows it.
/// </summary>
public enum NoticeSeverity
{
	/// <summary>Something the user may want to know; nothing is wrong.</summary>
	Information,

	/// <summary>Something that needs the user, or may cost something (an update, a picture that needs a fix).</summary>
	Warning,

	/// <summary>Something that did not work.</summary>
	Error
}

/// <summary>
/// The one mapping from a severity to the key of its icon, which the notices, the problem rows and the status lines of the pages share (design U20).
/// </summary>
public static class NoticeSeverities
{
	/// <summary>
	/// Gets the key of the icon of a severity.
	/// </summary>
	/// <param name="severity">The severity.</param>
	/// <returns>The key of the icon, a key of <c>TombLib.Icons</c>.</returns>
	public static string GetIconKey(NoticeSeverity severity) => severity switch
	{
		NoticeSeverity.Warning => "General/severity-warning",
		NoticeSeverity.Error => "General/severity-error",
		_ => "General/severity-info"
	};
}
