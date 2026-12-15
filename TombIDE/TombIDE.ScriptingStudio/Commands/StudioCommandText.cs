using Nickelony.Toolkit.Commands;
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
/// The access key of a menu is a string of the table too (<c>~TombIDE.MenuKeys.&lt;name&gt;</c>, one character), because the title of another language needs another letter. The
/// keys of the items are in <see cref="StudioAccessKeys"/>.
/// </para>
/// <para>
/// A missing text is answered as <see langword="null"/> (found with <see cref="ILocalizationService.TryGet"/>, not guessed from the fallback
/// text of the indexer), so a command that carries its own title (the palette commands) keeps it. A test lists every command of the studio
/// against the table.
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
		=> Translate("~TombIDE.MenuKeys." + menuPath[(menuPath.LastIndexOf('/') + 1)..]) is { Length: > 0 } key ? key[0] : null;

	/// <inheritdoc/>
	public string? GetCategory(CommandDescriptor command)
		=> command.Id.IndexOf('.') is > 0 and var dot ? Translate("~TombIDE.Categories." + command.Id[..dot]) : null;

	private string? Translate(string key)
		=> localization.TryGet(key, out string? text) ? text : null;
}
