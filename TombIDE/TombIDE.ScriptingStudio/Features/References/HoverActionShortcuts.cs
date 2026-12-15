using Nickelony.Toolkit.KeyBindings;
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
/// The keys are read once the window has made the key bindings (a hover shows long after), and each hover asks for the text again, so a changed binding shows at once; the empty text of the references pane names the same keys.
/// </remarks>
internal sealed class HoverActionShortcuts(DocumentSession documents, WorkbenchKeyBindingsFactory keysFactory, ReferencesViewModel references) : IStudioStartupStep, IDisposable
{
	private WorkbenchKeyBindings? _keys;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Modules;

	/// <inheritdoc/>
	public async Task StartAsync(CancellationToken cancellationToken)
	{
		_keys = await keysFactory.GetAsync(cancellationToken).ConfigureAwait(true);

		documents.HoverActionShortcut = GetShortcut;
		_keys.BindingsChanged += HandleBindingsChanged;

		references.RefreshEmptyText();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_keys is not null)
			_keys.BindingsChanged -= HandleBindingsChanged;

		documents.HoverActionShortcut = null;
	}

	private void HandleBindingsChanged(object? sender, BindingsChangedEventArgs e)
		=> references.RefreshEmptyText();

	private string? GetShortcut(ScriptHoverAction action)
	{
		string text = _keys?.GetDisplayText(action == ScriptHoverAction.GoToDefinition ? StudioCommandIds.EditGoToDefinition : StudioCommandIds.EditFindReferences) ?? string.Empty;

		return text.Length == 0 ? null : text;
	}
}
