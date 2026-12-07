using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Windows;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.State;
using TombIDE.ScriptingStudio.Tests.Hosting;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombIDE.ScriptingStudio.Workbench.Session;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// The studio composed the way the application composes it, for one project in a temporary folder: the real root, a project scope, and the
/// startup steps run as the host runs them. There is no WinForms host: the workbench window is taken from the scope and shown in a
/// plain WPF window. The harness belongs to the WPF test host thread (<see cref="WpfTestHost"/>).
/// </summary>
internal sealed class StudioHarness : IAsyncDisposable
{
	private Window? _window;
	private bool _isStopped;

	private StudioHarness(string root, string scriptFolder, ServiceProvider provider, AsyncServiceScope scope)
	{
		Root = root;
		ScriptFolder = scriptFolder;
		Provider = provider;
		Scope = scope;
	}

	/// <summary>Gets the project folder, which holds <c>Script\Script.txt</c> and <c>Notes.txt</c> unless a test seeded its own files.</summary>
	public string Root { get; }

	/// <summary>Gets the script folder: <c>Script</c> below the project folder, or the project folder itself when the harness was asked for that.</summary>
	public string ScriptFolder { get; }

	public string UserFolder => Path.Combine(Root, "user");

	public ServiceProvider Provider { get; }

	public AsyncServiceScope Scope { get; }

	public IServiceProvider Services => Scope.ServiceProvider;

	public WorkbenchView View => (WorkbenchView?)Services.GetRequiredService<ProjectScope>().Content
		?? throw new InvalidOperationException("The workbench was not built.");

	/// <summary>Composes the studio for a fresh project and runs its startup steps.</summary>
	/// <param name="seed">Writes files into the project folder (the script folder exists), or <see langword="null"/> for the two default files.</param>
	/// <param name="configure">Changes the service collection after the studio is composed, for fakes.</param>
	/// <param name="show">Whether the workbench window is shown (off screen) after the steps ran.</param>
	/// <param name="existingRoot">The project folder of an earlier harness, for a second session of the same project.</param>
	/// <param name="gameVersion">The game of the project: it decides the engine profile of the catalog (TR4 by default).</param>
	/// <param name="mainScriptName">The file name of the main script file of the project (<c>gameflow.json5</c> for a TRX project).</param>
	/// <param name="hasLanguageFile">Whether the engine has a default language file (a TRX project has none).</param>
	/// <param name="engineVersion">The version of the engine, or <see langword="null"/> when it is not known.</param>
	/// <param name="pluginsFolder">The plugins folder of the project (a TRNG project), or <see langword="null"/>.</param>
	/// <param name="beforeSteps">Runs after the scope exists and the project files are seeded and before the first startup step, for a test that watches the steps.</param>
	/// <param name="scriptFolderIsRoot">Whether the script folder is the project folder (the custom script folder of T46), so <c>.tide</c> lies below it.</param>
	public static async Task<StudioHarness> StartAsync(
		Action<StudioHarness>? seed = null,
		Action<IServiceCollection>? configure = null,
		bool show = true,
		string? existingRoot = null,
		bool scriptFolderIsRoot = false,
		Action<StudioHarness>? beforeSteps = null,
		TombLib.LevelData.TRVersion.Game gameVersion = TombLib.LevelData.TRVersion.Game.TR4,
		string mainScriptName = "Script.txt",
		bool hasLanguageFile = true,
		Version? engineVersion = null,
		string? pluginsFolder = null)
	{
		string root = existingRoot ?? Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"));
		string script = scriptFolderIsRoot ? root : Path.Combine(root, "Script");
		string user = Path.Combine(root, "user");

		Directory.CreateDirectory(script);

		var services = new ServiceCollection();

		services.AddSingleton<ILocalizationService, LocalizationService>();
		services.AddSingleton(WpfTestHost.Themes);
		services.AddSingleton(new StudioSettingsOptions(Path.Combine(user, "settings.json"), AccountSettingsFile: Path.Combine(user, "account.json")));
		services.AddSingleton(new StudioWorkbenchOptions(Path.Combine(user, "keys.json"), Path.Combine(user, "layouts.json")));
		services.AddSingleton(new StudioDockOptions(static _ => { }));
		services.AddSingleton(new StudioDocumentOptions(Path.Combine(user, "drafts"), TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(50)) { WatchRootRetry = TimeSpan.FromMilliseconds(200) });
		services.AddScriptingStudio();
		configure?.Invoke(services);

		ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
		AsyncServiceScope scope = provider.CreateAsyncScope();

		var source = new FakeProjectSource
		{
			ProjectRoot = root,
			ScriptFolder = script,
			EngineFolder = Path.Combine(root, "Engine"),
			GameVersion = gameVersion,
			EngineVersion = engineVersion,
			PluginsFolder = pluginsFolder,
			MainScriptFile = Path.Combine(script, mainScriptName),
			DefaultLanguageFile = hasLanguageFile ? Path.Combine(script, "English.txt") : null
		};

		scope.ServiceProvider.GetRequiredService<ProjectScope>().Initialize(source);

		var harness = new StudioHarness(root, script, provider, scope);

		if (existingRoot is not null)
		{
			// A second session of the same project: the files are the ones the first session left.
		}
		else if (seed is null)
		{
			File.WriteAllText(Path.Combine(script, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
			File.WriteAllText(Path.Combine(root, "Notes.txt"), "some notes\r\n");
		}
		else
		{
			seed(harness);
		}

		beforeSteps?.Invoke(harness);

		foreach (IStudioStartupStep step in StudioSteps.Order(scope.ServiceProvider.GetServices<IStudioStartupStep>()))
			await step.StartAsync(CancellationToken.None);

		if (show)
			harness.Show();

		return harness;
	}

	/// <summary>
	/// Stops the studio the way the host does (the stop steps save the session, then the window and the scope go) and keeps the project folder,
	/// so a second harness can start on it.
	/// </summary>
	/// <returns>The project folder.</returns>
	public async Task<string> StopAsync()
	{
		foreach (IStudioStopStep step in StudioSteps.Order(Services.GetServices<IStudioStopStep>()))
			await step.StopAsync(CancellationToken.None);

		await ReleaseAsync();

		_isStopped = true;

		return Root;
	}

	/// <summary>
	/// Ends the studio the way a crash does: no stop step runs (nothing is flushed or saved), the window and the services go, and the project folder is kept
	/// for a second harness.
	/// </summary>
	/// <returns>The project folder.</returns>
	public async Task<string> CrashAsync()
	{
		await ReleaseAsync();

		_isStopped = true;

		return Root;
	}

	/// <summary>Gets the folder that holds the drafts of every project of this harness (the user data of the test).</summary>
	public string DraftsFolder => Path.Combine(UserFolder, "drafts");

	/// <summary>Shows the workbench window where the screen cannot see it.</summary>
	public void Show()
	{
		_window = new Window
		{
			Content = View,
			Width = 1000,
			Height = 640,
			Left = -10000,
			Top = -10000,
			ShowInTaskbar = false,
			ShowActivated = false
		};

		_window.Show();
	}

	/// <summary>Takes a snapshot of the workbench window, for a person to look at.</summary>
	/// <param name="name">The file name without extension.</param>
	/// <param name="theme">The palette, for the file name.</param>
	/// <returns>The bitmap.</returns>
	public System.Windows.Media.Imaging.BitmapSource Render(string name, DarkUI.WPF.Theme theme, double dpi = 96.0)
		=> ThemeTestKit.Render(View, View.ActualWidth, View.ActualHeight, name, theme, dpi);

	public async ValueTask DisposeAsync()
	{
		// A stopped harness handed its folder to the next session, which deletes it.
		if (_isStopped)
			return;

		await ReleaseAsync();

		if (Directory.Exists(Root))
			Directory.Delete(Root, recursive: true);
	}

	private async Task ReleaseAsync()
	{
		if (_window is not null)
		{
			_window.Content = null;
			_window.Close();
		}

		(Services.GetRequiredService<ProjectScope>().Content as IDisposable)?.Dispose();

		// The services that write in the background finish their writes here, in this order and on this thread, before the container disposes anything: a container that has to wait
		// for a disposal resumes the services after it on a thread of the pool, and several of them belong to the UI thread. Nothing writes behind the deletion of the folder either.
		await FlushAsync(Services.GetService<SessionPersistence>());
		await FlushAsync(Services.GetService<DocumentDraftService>());
		await FlushAsync(Services.GetService<ProjectStateService>());
		await FlushAsync(Provider.GetService<NamedLayoutStore>());

		await Scope.DisposeAsync();
		await Provider.DisposeAsync();
	}

	private static async ValueTask FlushAsync(IAsyncDisposable? service)
	{
		if (service is not null)
			await service.DisposeAsync();
	}
}
