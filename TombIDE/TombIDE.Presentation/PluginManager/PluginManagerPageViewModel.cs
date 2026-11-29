using CommunityToolkit.Mvvm.Input;
using NLog;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Processes;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Loading;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// The Plugin Manager (plan step 7, design V17): the heading with the link to more plugins on its right, the list of plugins on the left and the details of the selected plugin on the right. It is
/// the page that the Plugins mode of the sidebar shows, for the engines that have plugins. It reads the list when it is first made (the plugins folder is made, the plugins of an older install are
/// taken, the plugins are deployed and the studio is told), and follows the project of the session while it is shown.
/// </summary>
/// <remarks>
/// The page cannot be left while an operation runs (<see cref="CanLeave"/>): the install, the removal and the deployment write into the project and the engine folder, and the project stays open
/// until they end, as it does for the pages of the Level Manager that work (phase 6 checkpoint).
/// </remarks>
public sealed class PluginManagerPageViewModel : ShellPageViewModel, IPageCommandSource
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly PluginManagerServices _services;
	private readonly string? _downloadAddress;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The project that the page shows the plugins of.</param>
	/// <param name="services">What the page needs from the application.</param>
	public PluginManagerPageViewModel(ProjectSessionViewModel session, PluginManagerServices services)
	{
		_services = services;
		_downloadAddress = session.Features.Plugins?.DownloadAddress;

		Session = session;
		Title = services.Text["TombIDE.Shell.Modes.Plugins.Title"];
		List = new PluginListViewModel(session, services);
		Details = new PluginDetailsViewModel(List, services.Text);

		DownloadCommand = new RelayCommand(OpenDownloadPage, () => _downloadAddress is not null);

		List.PluginsChanged += (_, _) => OnPropertyChanged(nameof(Context));
		List.BusyChanged += (_, _) => OnPropertyChanged(nameof(CanLeave));

		Loaded = List.LoadAsync();
	}

	/// <summary>Gets the project that the page shows the plugins of.</summary>
	public ProjectSessionViewModel Session { get; }

	/// <summary>Gets the list of plugins, on the left.</summary>
	public PluginListViewModel List { get; }

	/// <summary>Gets the details of the selected plugin, on the right.</summary>
	public PluginDetailsViewModel Details { get; }

	/// <summary>Gets a task that ends when the list was read for the first time.</summary>
	public Task Loaded { get; }

	/// <summary>Gets the key of the picture of the mode.</summary>
	public string IconKey => "ide-plugin-30";

	/// <summary>Gets the notice that the open converted the project file, which the page shows under its heading until it is dismissed, or <see langword="null"/>.</summary>
	public ConversionNoticeViewModel? Notice => Session.Notice;

	/// <summary>Gets a value indicating whether the engine has a page where more plugins are found, so that the heading has the link.</summary>
	public bool HasDownloadLink => _downloadAddress is not null;

	/// <summary>Gets the muted text after the title: "4 plugins", "0 plugins" while the list is empty.</summary>
	public string Context
	{
		get
		{
			int count = List.PluginCount;

			return _services.Text.Format(count == 1 ? "TombIDE.Shell.Modes.Plugins.ContextOne" : "TombIDE.Shell.Modes.Plugins.Context", count);
		}
	}

	/// <inheritdoc/>
	public override bool CanLeave => !List.IsBusy;

	/// <summary>Opens the page where more plugins are found in the browser (Download More Plugins).</summary>
	public ICommand DownloadCommand { get; }

	/// <inheritdoc/>
	public ICommand? FindCommand(string commandId) => commandId switch
	{
		ShellCommandIds.PluginInstallArchive => List.InstallArchiveCommand,
		ShellCommandIds.PluginInstallFolder => List.InstallFolderCommand,
		ShellCommandIds.PluginRefresh => List.RefreshCommand,
		ShellCommandIds.PluginOpenFolder => List.OpenFolderCommand,
		ShellCommandIds.PluginRemove or ShellCommandIds.DeleteSelected => List.RemoveCommand,
		ShellCommandIds.PluginDownload => DownloadCommand,
		_ => null
	};

	private void OpenDownloadPage()
	{
		if (_downloadAddress is not { } address)
			return;

		try
		{
			_services.Starter.OpenAddress(address);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The page {0} could not be opened.", address);

			_ = _services.Prompts.ShowErrorAsync(_services.Text["TombIDE.Shell.Title"], _services.Text.Format("TombIDE.Shell.PluginManager.Download.Failed", address, exception.Message));
		}
	}
}
