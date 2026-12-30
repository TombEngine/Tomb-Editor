using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Reflection;
using System.Windows.Controls;
using TestSupport;
using TombIDE.Core.Hosting;
using TombIDE.Core.Settings;
using TombIDE.Hosting;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The services of the program over a configuration folder of its own, which has the extensions in it.
/// </summary>
internal sealed class Ide : IDisposable
{
	private readonly string _folder = Directory.CreateTempSubdirectory("tombide-extensions-").FullName;
	private readonly List<string> _messages = [];

	private int _answers;

	public Ide(ExtensionFolder extensions, params string[] turnedOn)
		: this(extensions, static _ => { }, turnedOn)
	{
	}

	public Ide(ExtensionFolder extensions, Action<IServiceCollection> configure, params string[] turnedOn)
	{
		var environment = new AppEnvironment(_folder, Path.Combine(_folder, "TombIDE.exe"), _folder, _folder, "test");

		CopyFolder(extensions.Path, TombIdeExtensionsServiceCollectionExtensions.GetExtensionsFolder(environment));

		Store = new SettingsFile(_folder);

		if (turnedOn.Length > 0)
			_ = WpfTestHost.Await(new IdeSettingsStore(_folder).UpdateAsync(current => current with { ExtensionsTurnedOn = turnedOn }));

		IServiceCollection services = WpfTestHost.CreateApplicationServices()
			.AddTombIde(environment, Store)
			.AddSingleton<IMessageService>(Messages);

		configure(services);
		Provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
	}

	public ErrorMessages Messages { get; } = new();

	public SettingsFile Store { get; }

	public ServiceProvider Provider { get; }

	public IdeSettings Saved => WpfTestHost.Await(new IdeSettingsStore(_folder).LoadAsync());

	public T Get<T>() where T : notnull
		=> Provider.GetRequiredService<T>();

	/// <summary>Does what the program does before its window opens.</summary>
	public ExtensionStartup Start(params string[] args)
	{
		var startup = ActivatorUtilities.CreateInstance<ExtensionStartup>(Provider);

		startup.Start(args);
		_ = Get<CommandFailureReporter>();

		return startup;
	}

	public MenuItem FillMenu()
	{
		var bar = new TitleBarView { DataContext = Get<ShellViewModel>().TitleBar };

		Get<ExtensionsMenu>().Fill(bar.ExtensionsMenuItem, id => new HostCommand(Get<CommandHost>(), id));

		return bar.ExtensionsMenuItem;
	}

	public void Dispose()
	{
		WpfTestHost.Await(Provider.DisposeAsync().AsTask());

		try
		{
			Directory.Delete(_folder, recursive: true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// Windows keeps the DLLs of the extensions that ran locked until the process ends.
		}
	}

	/// <summary>Adds services to the script editor of every project, after those of the program.</summary>
	public static void ConfigureStudio(IServiceCollection services, Action<IServiceCollection> configure)
	{
		Func<IServiceProvider, object> create = services.Last(static service => service.ServiceType == typeof(StudioContainers)).ImplementationFactory!;

		services.AddSingleton(provider =>
		{
			var original = (StudioContainers)create(provider);
			var program = (Action<IServiceCollection>)typeof(StudioContainers).GetField("_configure", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(original)!;

			WpfTestHost.Await(original.DisposeAsync().AsTask());

			return new StudioContainers(studio =>
			{
				program(studio);
				configure(studio);
			});
		});
	}

	private static void CopyFolder(string source, string target)
	{
		foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
		{
			string copy = Path.Combine(target, Path.GetRelativePath(source, file));

			_ = Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
			File.Copy(file, copy);
		}
	}

	/// <summary>Runs a command of the only extension, as its menu item does, and waits for its answer, which is a message with the number of the answer before it: "3) Done".</summary>
	/// <returns>The answer without the number.</returns>
	public string Ask(string command)
	{
		StatusBarViewModel status = Get<StatusBarViewModel>();

		if (_answers++ == 0)
		{
			// TombIDE writes into the status bar too, right after an extension did.
			status.PropertyChanged += (_, _) => _messages.Add(status.Message);
		}

		string start = $": {_answers}) ";

		var item = new HostCommand(Get<CommandHost>(), Get<ExtensionCommands>().All.Single(entry => entry.Command.Name == command).Id);

		// The answer is there a moment before the run that gave it ends, and until then the command does not start again.
		WpfTestHost.WaitUntil(() => item.CanExecute(null), "the end of the run before of " + command);
		item.Execute(null);
		WpfTestHost.WaitUntil(() => Messages.Errors.Count > 0 || FindAnswer() is not null, "the answer to " + command, 60000);
		Assert.AreEqual(string.Empty, string.Join(";", Messages.Errors));

		string answer = FindAnswer()!;

		return answer[(answer.IndexOf(start, StringComparison.Ordinal) + start.Length)..].Trim();

		string? FindAnswer()
			=> _messages.Find(message => message.Contains(start, StringComparison.Ordinal));
	}

	/// <summary>Records the errors that the user would see.</summary>
	public sealed class ErrorMessages : IMessageService
	{
		public List<string> Errors { get; } = [];

		public void ShowInformation(string message, string caption = "") { }

		public void ShowError(string message, string caption = "")
			=> Errors.Add($"{caption}: {message}");

		public bool ShowConfirmation(string message, string caption = "", bool? defaultValue = null, bool isRisky = false)
			=> false;

		public T ShowConfirmation<T>(string message, string caption, T yesValue, T noValue, T? cancelValue = null, T? defaultValue = null, bool isRisky = false) where T : struct
			=> noValue;
	}

	/// <summary>The settings of the program on a file that can be made unwritable.</summary>
	public sealed class SettingsFile(string folder) : IIdeSettingsStore
	{
		private readonly IdeSettingsStore _store = new(folder);

		public bool Refuses { get; set; }

		public int Updates { get; private set; }

		public Task<IdeSettings> LoadAsync(CancellationToken cancellationToken = default)
			=> _store.LoadAsync(cancellationToken);

		public Task<IdeSettings> UpdateAsync(Func<IdeSettings, IdeSettings> change, CancellationToken cancellationToken = default)
		{
			Updates++;

			return Refuses ? Task.FromException<IdeSettings>(new IOException("The file is in use.")) : _store.UpdateAsync(change, cancellationToken);
		}
	}
}
