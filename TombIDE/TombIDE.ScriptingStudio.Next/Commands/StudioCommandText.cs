using Nickelony.Toolkit.Commands;
using System;
using TombLib.Workbench.Surfaces;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Commands;

/// <summary>
/// The titles of the commands and of the menus, from the string table of the studio (plan T3).
/// </summary>
/// <remarks>
/// <para>
/// A command title is the key <c>~TombIDE.Commands.&lt;id&gt;</c> (the id is the path, so <c>view.toolbar</c> is <c>Commands.view.toolbar</c> in
/// <c>TombIDE.json</c>), a menu title <c>~TombIDE.Menus.&lt;name&gt;</c> (the last segment of the menu path), and a category
/// <c>~TombIDE.Categories.&lt;area&gt;</c> where the area is the part of the id before the dot.
/// </para>
/// <para>
/// The localizer answers the last segment of a key it cannot find, and never <see langword="null"/>. A text that is the last segment of
/// its key is therefore a missing text, and the provider answers <see langword="null"/> for it, so a command that carries its own title (the
/// palette commands) keeps it. A test lists every command of the studio against the table.
/// </para>
/// </remarks>
internal sealed class StudioCommandText(ILocalizationService localization) : ICommandTextProvider
{
	/// <inheritdoc/>
	public string? GetTitle(CommandDescriptor command)
		=> Translate("~TombIDE.Commands." + command.Id);

	/// <inheritdoc/>
	public string? GetMenuTitle(string menuPath)
		=> Translate("~TombIDE.Menus." + menuPath[(menuPath.LastIndexOf('/') + 1)..]);

	/// <inheritdoc/>
	public char? GetMenuAccessKey(string menuPath)
		=> null;

	/// <inheritdoc/>
	public string? GetCategory(CommandDescriptor command)
		=> command.Id.IndexOf('.') is > 0 and var dot ? Translate("~TombIDE.Categories." + command.Id[..dot]) : null;

	private string? Translate(string key)
	{
		string text = localization[key];

		return string.Equals(text, key[(key.LastIndexOf('.') + 1)..], StringComparison.Ordinal) ? null : text;
	}
}
