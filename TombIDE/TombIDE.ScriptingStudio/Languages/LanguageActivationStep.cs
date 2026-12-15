using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Scripting;
using TombLib.Scripting.Languages;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Languages;

/// <summary>
/// Activates the language modules of the project (plan 2.5, T17): each module is registered once when the first binding of its language is active,
/// and activated for every binding of its language.
/// </summary>
/// <remarks>
/// <para>
/// A startup step of the project scope. It runs after the commands of the core are registered and before the window is built, so a module
/// contributes to the menus and the status bar before the user sees them. A module that throws is logged and left out; the others still
/// activate (a broken language must not take the studio down). The step is disposed with the scope, which removes every registration and
/// activation, and then the registry disposes the feature sets.
/// </para>
/// <para>
/// Nothing here branches on a language: the profile decides which bindings exist, and a module serves the language it names.
/// </para>
/// </remarks>
internal sealed class LanguageActivationStep(LanguageBindingRegistry registry, IServiceProvider services, ILogger<LanguageActivationStep> logger) : IStudioStartupStep, IDisposable
{
	private readonly List<IDisposable> _registrations = [];

	private bool _isDisposed;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Modules;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		foreach (IGrouping<IStudioLanguageModule, ActiveBinding> group in registry.Bindings.GroupBy(static binding => binding.Module))
		{
			IStudioLanguageModule module = group.Key;
			int first = _registrations.Count;

			try
			{
				IReadOnlyList<ActiveBinding> bindings = [.. group];

				_registrations.Add(module.Register(CreateContext(bindings)));

				foreach (ActiveBinding binding in bindings)
					_registrations.Add(module.Activate(binding));
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				logger.LogError(exception, "The module of the language {Language} failed to activate and is left out.", module.LanguageId);

				// What the module registered before it failed goes with it, so a left-out module leaves no command or setting behind.
				DisposeFrom(first);
			}
		}

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		DisposeFrom(0);
	}

	// Last in, first out: an activation goes before the registrations it leans on; one that fails to dispose does not keep the others alive.
	private void DisposeFrom(int first)
	{
		for (int i = _registrations.Count - 1; i >= first; i--)
		{
			try
			{
				_registrations[i].Dispose();
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				logger.LogWarning(exception, "A module registration did not dispose cleanly.");
			}
		}

		_registrations.RemoveRange(first, _registrations.Count - first);
	}

	private StudioModuleContext CreateContext(IReadOnlyList<ActiveBinding>? bindings = null)
		=> new(
			registry.Workspace,
			bindings ?? [],
			services.GetRequiredService<CommandHost>(),
			services.GetRequiredService<ISettingsRegistry>(),
			services.GetRequiredService<StatusBarService>(),
			services.GetRequiredService<IStudioPaneRegistry>(),
			services.GetRequiredService<StudioEditorRegistry>(),
			services.GetRequiredService<IStudioEditorMenus>(),
			services);
}
