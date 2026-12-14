using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using NLog;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Engines;
using TombIDE.Core.Processes;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Loading;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// The Plugin Manager (plan step 7, design V17): the heading with the Download More Plugins button on its right, the list of plugins on the left and the details of the selected plugin on the right. It is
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
	private bool _isDownloadMenuOpen;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The project that the page shows the plugins of.</param>
	/// <param name="services">What the page needs from the application.</param>
	/// <param name="downloadSources">The places where more plugins are found, in place of the ones of the engine data (for the tests of a list of several places), or <see langword="null"/> for the engine data.</param>
	public PluginManagerPageViewModel(ProjectSessionViewModel session, PluginManagerServices services, IReadOnlyList<PluginDownloadSource>? downloadSources = null)
	{
		_services = services;
		DownloadSources = [.. (downloadSources ?? session.Features.Plugins?.DownloadSources ?? []).Select(static source => new PluginDownloadSourceViewModel(source))];

		Session = session;
		Title = services.Text["TombIDE.Shell.Modes.Plugins.Title"];
		List = new PluginListViewModel(session, services);
		Details = new PluginDetailsViewModel(List, services.Text);

		DownloadCommand = new RelayCommand(Download, () => DownloadSources.Count > 0);
		OpenDownloadSourceCommand = new RelayCommand<PluginDownloadSourceViewModel>(OpenDownloadSource);

		List.PluginsChanged += (_, _) => OnPropertyChanged(nameof(Context));
		List.BusyChanged += (_, _) => OnPropertyChanged(nameof(CanLeave));

		Loaded = List.LoadAsync();

		// The last statement, so that a constructor that throws leaves nothing registered.
		session.Messenger.Register<SessionChangedMessage>(List);
	}

	/// <summary>Gets the project that the page shows the plugins of.</summary>
	public ProjectSessionViewModel Session { get; }

	/// <inheritdoc/>
	public override void Dispose()
	{
		List.Dispose();

		base.Dispose();
	}

	/// <summary>Gets the list of plugins, on the left.</summary>
	public PluginListViewModel List { get; }

	/// <summary>Gets the details of the selected plugin, on the right.</summary>
	public PluginDetailsViewModel Details { get; }

	/// <summary>Gets a task that ends when the list was read for the first time.</summary>
	public Task Loaded { get; }

	/// <summary>Gets the key of the picture of the mode.</summary>
	public string IconKey => "Misc/ide-plugins";

	/// <summary>Gets the notice that the open converted the project file, which the page shows under its heading until it is dismissed, or <see langword="null"/>.</summary>
	public ConversionNoticeViewModel? Notice => Session.Notice;

	/// <summary>Gets the places where the engine has more plugins, in the order of the engine data.</summary>
	public IReadOnlyList<PluginDownloadSourceViewModel> DownloadSources { get; }

	/// <summary>Gets a value indicating whether the engine has a place where more plugins are found, so that the heading has the Download More Plugins button.</summary>
	public bool HasDownloadLink => DownloadSources.Count > 0;

	/// <summary>Gets a value indicating whether there are several places, so that the button opens a list of them in place of a page.</summary>
	public bool HasSeveralDownloadSources => DownloadSources.Count > 1;

	/// <summary>Gets or sets a value indicating whether the list of places is open.</summary>
	public bool IsDownloadMenuOpen
	{
		get => _isDownloadMenuOpen;
		set => SetProperty(ref _isDownloadMenuOpen, value);
	}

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

	/// <summary>Opens the page where more plugins are found in the browser, or the list of places when there are several (Download More Plugins).</summary>
	public ICommand DownloadCommand { get; }

	/// <summary>Opens the page of one place of the list in the browser. The parameter is a <see cref="PluginDownloadSourceViewModel"/>.</summary>
	public ICommand OpenDownloadSourceCommand { get; }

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

	private void Download()
	{
		if (HasSeveralDownloadSources)
			IsDownloadMenuOpen = !IsDownloadMenuOpen;
		else if (DownloadSources.Count == 1)
			OpenAddress(DownloadSources[0].Address);
	}

	private void OpenDownloadSource(PluginDownloadSourceViewModel? source)
	{
		IsDownloadMenuOpen = false;

		if (source is not null)
			OpenAddress(source.Address);
	}

	private void OpenAddress(string address)
	{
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
