using System.Text.RegularExpressions;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// The text of the header of a menu item without its access key mark: the catalog writes an underscore before the access key (<c>_File</c>), and a doubled underscore is a literal one.
/// </summary>
internal static partial class MenuHeader
{
	[GeneratedRegex("_(.)", RegexOptions.CultureInvariant)]
	private static partial Regex Mark();

	/// <summary>
	/// Gets the header as it reads, without the mark of the access key.
	/// </summary>
	/// <param name="header">The <c>Header</c> of a menu item.</param>
	/// <returns>The plain text.</returns>
	public static string Of(object? header)
		=> header is string text ? Mark().Replace(text, "$1") : string.Empty;

	/// <summary>
	/// Gets the access key that the header marks, or <see langword="null"/> when it marks none.
	/// </summary>
	/// <param name="header">The <c>Header</c> of a menu item.</param>
	/// <returns>The character after the first single underscore.</returns>
	public static char? KeyOf(object? header)
	{
		if (header is not string text)
			return null;

		string unmarked = text.Replace("__", string.Empty, StringComparison.Ordinal);
		int mark = unmarked.IndexOf('_', StringComparison.Ordinal);

		return mark >= 0 && mark + 1 < unmarked.Length ? unmarked[mark + 1] : null;
	}
}
