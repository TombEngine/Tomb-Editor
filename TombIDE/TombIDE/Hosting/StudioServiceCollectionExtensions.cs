using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.IO;
using TombIDE.Core.Hosting;
using TombIDE.Presentation.Shell.Studio;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Shortcuts;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.Studio;
using TombLib.Theming.Wpf;
using TombLib.Utils;
using TombLib.WPF.Controls.FileTypes;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Wpf.Extensions.Panels;

namespace TombIDE.Hosting;

/// <summary>
/// The composition of the Scripting Studio inside the new TombIDE: the places where the studio keeps what it remembers, the containers that give every project a studio of its
/// own, and the factory that the shell asks for the studio of a session.
/// </summary>
public static class StudioServiceCollectionExtensions
{
	/// <summary>
	/// Registers the Scripting Studio hosting and the factory of the studio of a session. Call it before <c>AddTombIdeShell</c>, which registers the default factory (no studio) only when none is
	/// there.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="environment">Where this run of the IDE is.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// <para>
	/// One container for each project, and a few services for the user that all of them share (<see cref="StudioContainers"/> says why and which). Everything that belongs to a project lives and ends
	/// with the studio of that project: its documents, its search, its file watcher, the request router and the language servers, which start on the first document that needs one.
	/// </para>
	/// <para>
	/// What the studio remembers lives in the configuration folder of this run (the settings, the key bindings, the named layouts, the drafts of unsaved text) and not in the folder of the
	/// program, so a run on another configuration folder (a test, a smoke run) never touches the files of the old IDE. The agent settings are the suite's, in the application data folder of
	/// the Windows account (<see cref="SuiteUserData.AgentSettingsFile"/>), which every tool of the suite shares.
	/// </para>
	/// </remarks>
	public static IServiceCollection AddTombIdeStudio(this IServiceCollection services, AppEnvironment environment)
	{
		string configs = environment.ConfigDirectory;

		// The factory of the studio of a session publishes to the messenger of the IDE.
		services.AddTombIdeMessenger();

		// The agent settings belong to the Windows account and the whole suite.
		var settings = new StudioSettingsOptions(Path.Combine(configs, StudioSettingsOptions.UserFileName), SuiteUserData.AgentSettingsFile);

		// The studios of all projects and the shortcut table write the one file of the Studio's keys, as two TombIDE processes may: each takes the lock and merges.
		var workbench = new StudioWorkbenchOptions(
			Path.Combine(configs, StudioWorkbenchOptions.KeyBindingsFileName),
			Path.Combine(configs, StudioWorkbenchOptions.LayoutsFileName))
		{
			KeyBindingsStore = static path => new ShellKeyBindingOverrideStore(path)
		};
		var documents = new StudioDocumentOptions(Path.Combine(configs, "drafts"), TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(2.0), TimeSpan.FromMilliseconds(250));

		services.AddSingleton(provider => new StudioContainers(studio =>
		{
			studio.AddSingleton(settings);
			studio.AddSingleton(workbench);
			studio.AddSingleton(documents);
			// The title bar of the shell has the one Quick Pick and the one Back and Forward, so a studio makes none of its own.
			studio.AddSingleton(StudioShellHosting.Shell);
			studio.AddSingleton(provider.GetRequiredService<ILocalizationService>());
			// The studios of all projects share the one theme service of the application: the bridge of the Workbench registers itself with it.
			studio.AddSingleton(provider.GetRequiredService<AppThemeService>());
			studio.AddSingleton(provider.GetRequiredService<IUiDispatcher>());
			// The keyboard page of the Options window lists the one shortcut table of TombIDE; it is asked for when a studio opens its Options, after the shell exists.
			studio.AddSingleton<IShortcutSourceProvider>(_ => provider.GetRequiredService<ShellShortcutSources>());
			// The page "Startup" of the Options window shows what the shell keeps about how the IDE starts.
			studio.AddSingleton<IStartupPreferences>(_ => provider.GetRequiredService<StartupPreferences>());
			// The page "File types" of the Options window shows which program opens the file types of the suite, and gives them to this copy.
			studio.AddSingleton<IFileTypesService>(new SuiteFileTypesService());
			// The page "Agents" of the Options window lists the commands of the bridge of the projects too, which the shell serves; it is asked for when a studio opens its Options.
			studio.AddSingleton(_ => provider.GetService<HostAgentTools>() ?? HostAgentTools.None);
			// The status bar of the window shows the agents of every studio.
			studio.AddSingleton(_ => provider.GetRequiredService<AgentStatusList>());
			// The dock of each studio shows the panels of the extensions, which are asked for when the studio starts.
			studio.AddSingleton(_ => provider.GetRequiredService<ExtensionPanels>());
			_ = studio.AddStudioLogging();
		}));

		services.AddSingleton<AgentStatusList>();
		services.AddSingleton<StudioFocus>();
		services.AddSingleton<ISessionStudioFactory, SessionStudioFactory>();

		return services;
	}
}
