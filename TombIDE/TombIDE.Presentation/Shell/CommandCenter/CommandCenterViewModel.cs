using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Localization;
using Nickelony.Toolkit.QuickPick;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TombIDE.Core.Recents;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.Shell.CommandCenter;

/// <summary>
/// The Command Center of the title bar (step 4.2b, design V07 and V24): the box that stays in the bar, and the quick pick that opens over it. It is the one quick pick of the application: the
/// controller of the Toolkit with the modes of the shell (the pages, <c>&gt;</c> the commands, <c>project </c> the projects) and the modes that the Scripting Studio of the project in front adds
/// (the files, the symbols, go to line, ...). The modes are composed again each time the quick pick opens and when the session or the page in front changes: the empty prefix lists the files on
/// the Script page and the pages elsewhere, and <c>&gt;</c> lists the commands of the shell and of the studio together. The box is a button, so that the recent items of the modes are the same
/// whichever way the quick pick was opened.
/// </summary>
public sealed class CommandCenterViewModel : ObservableObject
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	// The commands of the studio that the shell offers under its own key, so the one list shows each once and the shell's row wins: the studio's Keyboard Shortcuts opens the same table as
	// ShellCommandIds.ShowShortcuts. The studio's ids are strings here because the shell does not reference the studio.
	private static readonly HashSet<string> s_offeredByTheShell = new(StringComparer.Ordinal) { "options.keyboardShortcuts" };

	private readonly Localizer _text;
	private readonly IShortcutTexts _shortcuts;
	private readonly IRecentProjectsStore _recentProjects;
	private readonly IRecentProjectSummaryReader _summaries;
	private readonly IQuickPickRecentStore _recentItems;

	private ShellViewModel? _shell;
	private QuickPickController? _controller;
	private (ProjectSessionViewModel? Session, bool IsScriptInFront) _composedFor;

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
		_recentItems = recentItems ?? new InMemoryQuickPickRecentStore();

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
	/// <param name="prefix">The prefix of the mode (<see cref="CommandCenterModes"/>), and the text after it, which is empty for the box and the keys.</param>
	public void Open(string prefix)
	{
		// The studio may have added modes since the quick pick was made, and the page in front decides what the empty prefix lists.
		// A quick pick that was just made has composed its modes already.
		bool isNew = _controller is null;
		QuickPickController controller = Controller;

		if (!isNew)
		{
			controller.SetModes(ComposeModes());

			_composedFor = GetComposition();
		}

		controller.Open(prefix);

		OnPropertyChanged(nameof(IsOpen));
	}

	/// <summary>
	/// Composes the modes of the quick pick for the session and the page in front: the modes of the shell, and the modes of the Scripting Studio of the session when it has one.
	/// </summary>
	/// <returns>The modes; the empty prefix is the files of the studio on the Script page and the pages elsewhere.</returns>
	internal IReadOnlyList<QuickPickMode> ComposeModes()
	{
		ShellViewModel shell = _shell ?? throw new InvalidOperationException("The Command Center is not attached to the shell.");
		ProjectSessionViewModel? session = shell.ActiveSession;
		IReadOnlyList<QuickPickMode> studioModes = session?.Studio?.QuickPickModes ?? [];
		bool isScriptInFront = session?.Navigation.Current?.PageId == ShellPageIds.Script;

		QuickPickMode? studioFiles = studioModes.FirstOrDefault(static mode => GetPrefix(mode) == CommandCenterModes.GoTo);
		QuickPickMode? studioCommands = studioModes.FirstOrDefault(static mode => GetPrefix(mode) == CommandCenterModes.Commands);
		QuickPickMode? firstFiles = isScriptInFront ? studioFiles : null;

		var shellCommands = new ShellCommandsQuickPickProvider(shell.Commands, _shortcuts, _text);
		IQuickPickProvider commands = studioCommands is null ? shellCommands : new CompositeQuickPickProvider([shellCommands, Studio(session, studioCommands.Provider, s_offeredByTheShell)]);

		var modes = new List<QuickPickMode>
		{
			firstFiles is not null
				? new QuickPickMode(Studio(session, firstFiles.Provider), CommandCenterModes.GoTo)
				: new QuickPickMode(new ShellGoToQuickPickProvider(shell, _text), CommandCenterModes.GoTo),
			new QuickPickMode(commands, CommandCenterModes.Commands),
			new QuickPickMode(new ProjectsQuickPickProvider(shell, _recentProjects, _summaries, _text), CommandCenterModes.Projects)
		};

		// The mode that the empty prefix does not list stays one prefix away, so neither the files nor the pages are out of reach.
		if (firstFiles is not null)
			modes.Add(new QuickPickMode(new ShellGoToQuickPickProvider(shell, _text), CommandCenterModes.Pages));
		else if (studioFiles is not null)
			modes.Add(new QuickPickMode(Studio(session, studioFiles.Provider), CommandCenterModes.Files));

		HashSet<string> taken = [.. modes.Select(static mode => GetPrefix(mode))];

		foreach (QuickPickMode mode in studioModes)
		{
			// A studio mode that the shell has a mode for under the same prefix is the shell's; the empty prefix and <c>&gt;</c> were composed above.
			if (taken.Add(GetPrefix(mode)))
				modes.Add(new QuickPickMode(Studio(session, mode.Provider), GetPrefix(mode)));
		}

		return modes;
	}

	/// <summary>
	/// Connects the Command Center to the shell that its modes act on.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
	{
		_shell = shell;

		shell.NavigationChanged += (_, _) => Recompose();
	}

	private static string GetPrefix(QuickPickMode mode)
		=> mode.Prefix ?? mode.Provider.Prefix;

	private (ProjectSessionViewModel? Session, bool IsScriptInFront) GetComposition()
		=> (_shell?.ActiveSession, _shell?.ActiveSession?.Navigation.Current?.PageId == ShellPageIds.Script);

	// The quick pick takes a new set of modes when the session or the page in front changed (an open quick pick keeps the modes it started with). A move inside a document changes neither, so the
	// history that grows with every caret jump costs nothing here.
	private void Recompose()
	{
		if (_controller is null || GetComposition() == _composedFor)
			return;

		_composedFor = GetComposition();

		_controller.SetModes(ComposeModes());
	}

	// A mode of the studio acts on the documents of its session, which the Script page shows: the page comes to the front first.
	private static IQuickPickProvider Studio(ProjectSessionViewModel? session, IQuickPickProvider provider, IReadOnlySet<string>? leftOut = null)
		=> session is null ? provider : new StudioQuickPickProvider(provider, session.ShowScriptPage, leftOut);

	private QuickPickController CreateController()
	{
		QuickPickMode[] modes = [.. ComposeModes()];

		_composedFor = GetComposition();

		QuickPickControllerOptions options = QuickPickControllerOptions.Default with
		{
			EnableHelpMode = true,
			HelpModeName = _text["TombIDE.Shell.CommandCenter.Modes.Name"],
			HelpModePlaceholder = _text["TombIDE.Shell.CommandCenter.Modes.Placeholder"],
			HelpModeEmptyText = _text["TombIDE.Shell.CommandCenter.Modes.Empty"]
		};

		var controller = new QuickPickController(modes, _recentItems, options, dispatcher: null, timeProvider: null, ReportFault);

		controller.Changed += (_, _) => OnPropertyChanged(nameof(IsOpen));

		return controller;
	}

	private static void ReportFault(Exception exception)
		=> s_logger.Warn(exception, "The Command Center contained a failure.");
}
