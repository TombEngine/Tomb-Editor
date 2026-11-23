using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// The command that looks up the word at the caret in the Script Catalog (F12, as in WinForms) and shows its description in the reference split.
/// </summary>
internal sealed class ScriptCatalogCommands(CommandHost host, ReferenceDescriptionService descriptions, DocumentSession documents, ILocalizationService localization) : IStudioStartupStep, IDisposable
{
	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.scriptCatalog", CreateCommands());
		documents.ActiveViewChanged += HandleActiveViewChanged;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		documents.ActiveViewChanged -= HandleActiveViewChanged;

		_registration?.Dispose();
	}

	private IEnumerable<CommandDescriptor> CreateCommands()
	{
		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditGoToDefinition, CommandKind.Action, (_, _) => GoToDefinitionAsync())
			.WithMenuPlacement("Edit")
			.WithAvailability(GoToDefinitionReason);

		yield return CommandDescriptor
			.CreateWithoutResult(StudioCommandIds.EditLookUpInCatalog, CommandKind.Action, (_, _) => documents.ActiveView is { } view ? descriptions.LookupAsync(view) : Task.CompletedTask)
			.WithMenuPlacement("Edit")
			.WithAvailability(Reason);
	}

	// F12: the definition when the language has one at the caret, else the entry of the catalog (so F12 on a ClassicScript command still opens its description).
	private async Task GoToDefinitionAsync()
	{
		if (documents.ActiveView is not { } view)
			return;

		if (view.Features?.Definitions is not null && await view.GoToDefinitionAsync().ConfigureAwait(true))
			return;

		if (descriptions.HasCatalogFor(documents.BindingOf(view)))
			_ = await descriptions.LookupAsync(view).ConfigureAwait(true);
	}

	private string? GoToDefinitionReason()
	{
		if (documents.ActiveView is not { } view)
			return localization["~TombIDE.Edit.NoEditor"];

		return view.Features?.Definitions is not null || descriptions.HasCatalogFor(documents.BindingOf(view)) ? null : localization["~TombIDE.Edit.NoLanguageFeature"];
	}

	private string? Reason()
	{
		if (documents.ActiveView is not { } view)
			return localization["~TombIDE.Edit.NoEditor"];

		if (view.Features?.Hover is null)
			return localization["~TombIDE.Edit.NoLanguageFeature"];

		// The lookup is a lookup in the catalog: a language that no catalog of the engine serves (Lua, GameFlow, TRX) has nothing to look up, however good its hover is.
		return descriptions.HasCatalogFor(documents.BindingOf(view)) ? null : localization["~TombIDE.ScriptCatalog.NoCatalogForLanguage"];
	}

	private void HandleActiveViewChanged(object? sender, EventArgs e)
		=> host.RaiseStateChanged();
}

/// <summary>
/// The default keys (owner rule of 2026-11-23, the standard wins): F12 is Go to Definition, which falls back to the catalog where the language has no definition at the caret
/// (a ClassicScript command is not a definition, so F12 on it opens its description as WinForms did); the lookup itself is Ctrl+K Ctrl+I, the key of VS Code for the information
/// card of a symbol. The preset of the classic keys gives the lookup F12 back.
/// </summary>
internal sealed class ScriptCatalogKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditGoToDefinition, KeyScope.Editor, new KeyStroke(KeyCode.F12, KeyModifiers.None));
		yield return new WorkbenchKeyBinding(StudioCommandIds.EditLookUpInCatalog, KeyScope.Editor, [new KeyChord(primary.Stroke(KeyCode.K), primary.Stroke(KeyCode.I))]);
	}
}
