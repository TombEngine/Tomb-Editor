using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.References;

/// <summary>
/// The commands of the references (plan phase 7): Find All References (Shift+F12) and Rename Symbol (F2), in the Edit menu after the go-to commands, available while
/// the language of the active document offers them.
/// </summary>
internal sealed class ReferencesCommands(CommandHost host, ReferencesViewModel references, DocumentSession documents, StudioLayoutService layouts, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.references", CreateCommands());

		references.ShowRequested += HandleShowRequested;
		documents.ActiveViewChanged += HandleActiveViewChanged;
		documents.FindReferencesAtHandler = FindReferencesAtAsync;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		references.ShowRequested -= HandleShowRequested;
		documents.ActiveViewChanged -= HandleActiveViewChanged;
		documents.FindReferencesAtHandler = null;

		_registration?.Dispose();
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditFindReferences, CommandKind.Action, (_, _) => documents.ActiveView is { } view ? references.FindAsync(view) : Task.CompletedTask)
			.WithSupport(() => documents.Supports(static features => features.References is not null))
			.WithAvailability(() => Reason(static features => features.References is not null));

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditRename, CommandKind.Interactive, (_, _) => documents.ActiveView is { } view ? references.RenameAsync(view) : Task.CompletedTask)
			.WithSupport(() => documents.Supports(static features => features.Rename is not null))
			.WithAvailability(() => Reason(static features => features.Rename is not null));
	}

	// The link of the hover card asks for the references of the item under the pointer: the editor that shows the document, never the caret of another one.
	private Task FindReferencesAtAsync(DocumentUri documentUri, int offset, CancellationToken cancellationToken)
	{
		ScriptEditorView? view = documents.ActiveView is { } active && active.DocumentUri == documentUri ? active : documents.Views.FirstOrDefault(candidate => candidate.DocumentUri == documentUri);

		return view is null ? Task.CompletedTask : references.FindAtAsync(view, offset);
	}

	private string? Reason(Func<TombLib.Scripting.Languages.LanguageFeatures, bool> offers)
	{
		if (documents.ActiveView is not { } view)
			return localization["~TombIDE.Edit.NoEditor"];

		return view.Features is { } features && offers(features) ? null : localization["~TombIDE.Edit.NoLanguageFeature"];
	}

	private void HandleActiveViewChanged(object? sender, EventArgs e)
		=> host.RaiseCommandStateChanged();

	private void HandleShowRequested(object? sender, EventArgs e)
	{
		if (layouts.Dock is { } dock)
			dock.ShowAndFocusPane(StudioPaneIds.References);
	}
}

/// <summary>
/// The default keys of the references commands: Shift+F12 and F2, as in Visual Studio Code.
/// </summary>
internal sealed class ReferencesKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditFindReferences, KeyScope.Editor, new KeyStroke(KeyCode.F12, KeyModifiers.Shift));
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditRename, KeyScope.Editor, new KeyStroke(KeyCode.F2, KeyModifiers.None));
	}
}
