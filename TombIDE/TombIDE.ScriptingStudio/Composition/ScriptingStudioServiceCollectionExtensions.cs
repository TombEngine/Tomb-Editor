using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using System;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The composition root of the new Scripting Studio.
/// </summary>
public static class ScriptingStudioServiceCollectionExtensions
{
	/// <summary>
	/// Registers the new studio: the UI dispatcher and, per slice, one <c>AddStudio...()</c> call. Scoped services live as long as one
	/// opened project (the host factory creates the scope, plan 2.5 and T40).
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="uiDispatcher">
	/// The dispatcher of the UI thread, or <see langword="null"/> to capture the one of the calling thread, which must be the UI thread
	/// (the dispatcher refuses a thread-pool thread, and a scope can resolve on any thread, so it is captured once, here).
	/// </param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// <para>
	/// Logging is registered by the
	/// application (<see cref="StudioLoggingServiceCollectionExtensions.AddStudioLogging"/>), because the log starts before the composition.
	/// </para>
	/// <para>
	/// A slice is one extension method that registers what the slice owns and nothing of another slice, so a test can compose a single slice.
	/// A later phase adds its slice here with one more line. The dispatcher is registered with <c>TryAdd</c>, so a host or the workbench that
	/// registers its own first wins.
	/// </para>
	/// </remarks>
	public static IServiceCollection AddScriptingStudio(this IServiceCollection services, IUiDispatcher? uiDispatcher = null)
	{
		ArgumentNullException.ThrowIfNull(services);

		// ILogger<T> for the slices; the application adds the NLog provider (AddStudioLogging).
		services.AddLogging();

		services.TryAddSingleton<IUiDispatcher>(uiDispatcher ?? UiDispatcher.FromCurrent());

		return services
			.AddStudioCommands()
			.AddStudioHosting()
			.AddStudioLanguages()
			.AddStudioWorkspace()
			.AddStudioAutomation()
			.AddStudioProjectState()
			.AddStudioSettings()
			.AddStudioDocuments()
			.AddStudioEditorFeatures()
			.AddStudioBuilding()
			.AddStudioExplorer()
			.AddStudioOutline()
			.AddStudioSearch()
			.AddStudioLanguageModules()
			.AddStudioNavigation()
			.AddStudioWorkbench()
			.AddStudioEditorViewCommands()
			.AddStudioDrafts()
			.AddStudioAgentBridge();
	}
}
