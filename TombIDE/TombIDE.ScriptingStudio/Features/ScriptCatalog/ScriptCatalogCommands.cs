using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// The command that looks up the word at the caret in the Script Catalog (F12, as in WinForms) and shows its description in the reference split.
/// </summary>
internal sealed class ScriptCatalogCommands(CommandHost host, ReferenceDescriptionService descriptions, DocumentSession documents, ScriptWorkspace workspace, ILocalizationService localization) : IStudioStartupStep, IDisposable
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
			.WithMenuPlacement("Edit")
			.WithAvailability(Reason);
	}

	private string? Reason()
	{
		if (documents.ActiveView is not { } view)
			return localization["~TombIDE.Edit.NoEditor"];

		if (view.Features?.Hover is null)
			return localization["~TombIDE.Edit.NoLanguageFeature"];

		// The lookup is a lookup in the catalog: a language that no catalog of the engine serves (Lua, GameFlow, TRX) has nothing to look up, however good its hover is.
		ActiveBinding? binding = documents.BindingOf(view);

		return binding is not null && workspace.Profile.Catalogs.Any(source => source.Language is null || source.Language == binding.Language.Id) ? null : localization["~TombIDE.ScriptCatalog.NoCatalogForLanguage"];
	}

	private void HandleActiveViewChanged(object? sender, EventArgs e)
		=> host.RaiseStateChanged();
}

/// <summary>
/// The default key of the lookup: F12, as in WinForms (the go to commands of the language have Ctrl+F12 and Ctrl+Shift+F12).
/// </summary>
internal sealed class ScriptCatalogKeyBindings : IKeyBindingContributor
{
	/// <inheritdoc/>
	public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
	{
		yield return WorkbenchKeyBinding.Create(StudioCommandIds.EditLookUpInCatalog, KeyScope.Editor, new KeyStroke(KeyCode.F12, KeyModifiers.None));
	}
}
