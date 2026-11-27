using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using Nickelony.Toolkit.QuickPick;
using NLog;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Recents;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Presentation.Shell.CommandCenter;

/// <summary>
/// The Command Center of the title bar (step 4.2b, design V07 and V24): the box that stays in the bar, and the quick pick that opens over it. The quick pick is the controller of the Toolkit
/// with three modes: go to a page (no prefix), the commands of the shell (<c>&gt;</c>) and the projects (<c>#</c>); the popup that shows it is the one the Scripting Studio uses, in the
/// WPF layer. The box is a button, so that the recent items of the modes are the same whichever way the quick pick was opened.
/// </summary>
public sealed class CommandCenterViewModel : ObservableObject
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly Localizer _text;
	private readonly IShortcutTexts _shortcuts;
	private readonly IRecentProjectsStore _recentProjects;
	private readonly IRecentProjectSummaryReader _summaries;
	private readonly IQuickPickRecentStore _recentItems;

	private ShellViewModel? _shell;
	private QuickPickController? _controller;

	/// <summary>
	/// Creates the Command Center.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="shortcuts">The shortcuts that the box and the rows show.</param>
	/// <param name="recentProjects">The recent projects that the projects mode lists.</param>
	/// <param name="summaries">Reads the name and the engine of a recent project.</param>
	/// <param name="recentItems">Keeps the items that were chosen last in each mode between runs, or <see langword="null"/> to keep them for the run.</param>
	public CommandCenterViewModel(
		Localizer text,
		IShortcutTexts shortcuts,
		IRecentProjectsStore recentProjects,
		IRecentProjectSummaryReader summaries,
		IQuickPickRecentStore? recentItems = null)
	{
		_text = text;
		_shortcuts = shortcuts;
		_recentProjects = recentProjects;
		_summaries = summaries;
		_recentItems = recentItems ?? new MemoryRecentStore();

		OpenGoToCommand = new RelayCommand(() => Open(CommandCenterModes.GoTo));
		OpenCommandsCommand = new RelayCommand(() => Open(CommandCenterModes.Commands));
		OpenProjectsCommand = new RelayCommand(() => Open(CommandCenterModes.Projects));

		shortcuts.Changed += (_, _) =>
		{
			OnPropertyChanged(nameof(Hint));
			OnPropertyChanged(nameof(Tooltip));
		};
	}

	/// <summary>Gets the text of the box: "Go to file or command".</summary>
	public string Placeholder => _text["TombIDE.Shell.CommandCenter.Placeholder"];

	/// <summary>Gets the shortcut that the box shows at its right edge: the key that opens the first mode.</summary>
	public string Hint => _shortcuts.Get(ShellCommandIds.GoToAnything);

	/// <summary>Gets the tooltip of the box: it names the key of the first mode and of the commands mode.</summary>
	public string Tooltip => _text.Format("TombIDE.Shell.CommandCenter.Tooltip", _shortcuts.Get(ShellCommandIds.GoToAnything), _shortcuts.Get(ShellCommandIds.ShowAllCommands));

	/// <summary>Opens the quick pick in the first mode.</summary>
	public ICommand OpenGoToCommand { get; }

	/// <summary>Opens the quick pick in the commands mode.</summary>
	public ICommand OpenCommandsCommand { get; }

	/// <summary>Opens the quick pick in the projects mode.</summary>
	public ICommand OpenProjectsCommand { get; }

	/// <summary>Gets a value indicating whether the quick pick is open.</summary>
	public bool IsOpen => _controller?.State.IsOpen == true;

	/// <summary>
	/// Gets the controller of the quick pick, which the popup of the view shows. It is made on first use, on the thread that asks (the UI thread), because it takes the synchronization context of
	/// that thread.
	/// </summary>
	public QuickPickController Controller
		=> _controller ??= CreateController();

	/// <summary>
	/// Opens the quick pick in a mode.
	/// </summary>
	/// <param name="prefix">The prefix of the mode (<see cref="CommandCenterModes"/>); the text after it is empty.</param>
	public void Open(string prefix)
	{
		Controller.Open(prefix);

		OnPropertyChanged(nameof(IsOpen));
	}

	/// <summary>
	/// Connects the Command Center to the shell that its modes act on.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
		=> _shell = shell;

	private QuickPickController CreateController()
	{
		ShellViewModel shell = _shell ?? throw new InvalidOperationException("The Command Center is not attached to the shell.");
		QuickPickMode[] modes =
		[
			new QuickPickMode(new ShellGoToQuickPickProvider(shell, _text), CommandCenterModes.GoTo),
			new QuickPickMode(new ShellCommandsQuickPickProvider(shell.Commands, _shortcuts, _text), CommandCenterModes.Commands),
			new QuickPickMode(new ProjectsQuickPickProvider(shell, _recentProjects, _summaries, _text), CommandCenterModes.Projects)
		];

		QuickPickControllerOptions options = QuickPickControllerOptions.Default with
		{
			EnableHelpMode = true,
			HelpModeName = _text["TombIDE.Shell.CommandCenter.Modes.Name"],
			HelpModePlaceholder = _text["TombIDE.Shell.CommandCenter.Modes.Placeholder"],
			HelpModeEmptyText = _text["TombIDE.Shell.CommandCenter.Modes.Empty"]
		};

		var controller = new QuickPickController(modes, _recentItems, options, timeProvider: null, ReportFault);

		controller.Changed += (_, _) => OnPropertyChanged(nameof(IsOpen));

		return controller;
	}

	private static void ReportFault(Exception exception)
		=> s_logger.Warn(exception, "The Command Center contained a failure.");

	// Keeps the items that were chosen last for the life of the run, when the application gave no store.
	private sealed class MemoryRecentStore : IQuickPickRecentStore
	{
		private IReadOnlyDictionary<string, IReadOnlyList<string>> _keysByPrefix = new Dictionary<string, IReadOnlyList<string>>();

		public Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> LoadAsync(CancellationToken cancellationToken)
			=> Task.FromResult(_keysByPrefix);

		public Task<bool> SaveAsync(IReadOnlyDictionary<string, IReadOnlyList<string>> keysByPrefix)
		{
			_keysByPrefix = keysByPrefix;

			return Task.FromResult(true);
		}
	}
}
