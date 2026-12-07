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
/// The command that looks up the word at the caret in the Script Catalog and shows its description in the reference split.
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
			.CreateWithoutResult(StudioCommandIds.EditLookUpInCatalog, CommandKind.Action, (_, _) => documents.ActiveView is { } view ? descriptions.LookupAsync(view) : Task.CompletedTask)
			.WithSupport(Supports)
			.WithAvailability(Reason);
	}

	// Only a language that the catalog of the engine serves can look a word up; the menus hide the command for the others, and dim it with no editor open.
	private bool Supports()
		=> documents.ActiveView is not { } view || (view.Features?.Hover is not null && descriptions.HasCatalogFor(documents.BindingOf(view)));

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
		=> host.RaiseCommandStateChanged();
}

/// <summary>
/// The default key of the lookup (owner rule of 2026-11-23, the standard wins): Ctrl+K Ctrl+I, the key of VS Code for the information
/// card of a symbol. The preset of the classic keys gives the lookup F12 back.
/// </summary>
internal sealed class ScriptCatalogKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		yield return new WorkbenchKeyBinding(StudioCommandIds.EditLookUpInCatalog, KeyScope.Editor, [new KeyChord(primary.Stroke(KeyCode.K), primary.Stroke(KeyCode.I))]);
	}
}
