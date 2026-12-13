using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Keys;

namespace TombIDE.ScriptingStudio.Features.References;

/// <summary>
/// Gives the links of the hover card ("Go to Definition", "Find References") the keys of the commands that do the same for the caret, as they are bound now, so the card shows them as
/// secondary text and follows a key the user changed.
/// </summary>
/// <remarks>
/// The keys are read once the window has made the key bindings (a hover shows long after), and each hover asks for the text again, so a changed binding shows at once.
/// </remarks>
internal sealed class HoverActionShortcuts(DocumentSession documents, WorkbenchKeyBindingsFactory keysFactory) : IStudioStartupStep, IDisposable
{
	private WorkbenchKeyBindings? _keys;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Modules;

	/// <inheritdoc/>
	public async Task StartAsync(CancellationToken cancellationToken)
	{
		_keys = await keysFactory.GetAsync(cancellationToken).ConfigureAwait(true);

		documents.HoverActionShortcut = GetShortcut;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> documents.HoverActionShortcut = null;

	private string? GetShortcut(ScriptHoverAction action)
	{
		string text = _keys?.GetDisplayText(action == ScriptHoverAction.GoToDefinition ? StudioCommandIds.EditGoToDefinition : StudioCommandIds.EditFindReferences) ?? string.Empty;

		return text.Length == 0 ? null : text;
	}
}
