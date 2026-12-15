using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombIDE.Core.Processes;
using TombIDE.Core.Settings;
using TombIDE.Presentation.Shell.CodeEditors;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Sidebar;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The region of the sidebar (step 4.3, design V07 and [SHELL-MODES], [SHELL-SHORTCUTS]): the modes of the project in front, the program shortcuts and the button that adds one. With no
/// project in front there are no modes, only the shortcuts of the suite. The sidebar is disabled while the project is loading.
/// </summary>
public sealed class SidebarViewModel : ObservableObject
{
	/// <summary>The id of the tile that opens the script folder in Visual Studio Code; it is not a page.</summary>
	public const string CodeEditorModeId = "vscode";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly Localizer _text;
	private readonly IIdeSettingsStore _settings;
	private readonly SuiteTools _suite;
	private readonly IProgramStarter _starter;
	private readonly CodeEditorWorkflow _codeEditor;
	private readonly IDialogService _dialogs;
	private readonly IShellPrompts _prompts;
	private readonly ObservableCollection<SidebarModeViewModel> _modes = [];
	private readonly ObservableCollection<SidebarShortcutViewModel> _shortcuts = [];

	private ShellViewModel? _shell;
	private IReadOnlyList<string> _paths = [];
	private Task _initialLoad = Task.CompletedTask;

	/// <summary>
	/// Creates the region.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="settings">Keeps the shortcuts of the user.</param>
	/// <param name="suite">The tools of the suite that a new user starts with.</param>
	/// <param name="starter">Starts the programs of the shortcuts.</param>
	/// <param name="codeEditor">Opens the script folder in Visual Studio Code.</param>
	/// <param name="dialogs">Shows the picker of a program to add.</param>
	/// <param name="prompts">Tells the user what went wrong.</param>
	public SidebarViewModel(
		Localizer text,
		IIdeSettingsStore settings,
		SuiteTools suite,
		IProgramStarter starter,
		CodeEditorWorkflow codeEditor,
		IDialogService dialogs,
		IShellPrompts prompts)
	{
		_text = text;
		_settings = settings;
		_suite = suite;
		_starter = starter;
		_codeEditor = codeEditor;
		_dialogs = dialogs;
		_prompts = prompts;

		Modes = new ReadOnlyObservableCollection<SidebarModeViewModel>(_modes);
		Shortcuts = new ReadOnlyObservableCollection<SidebarShortcutViewModel>(_shortcuts);
		AddShortcutCommand = new AsyncRelayCommand(PickShortcutAsync);
	}

	/// <summary>Gets the modes of the project in front, in order; empty on the start page.</summary>
	public ReadOnlyObservableCollection<SidebarModeViewModel> Modes { get; }

	/// <summary>Gets the program shortcuts: the FLEP shortcut of the project first, when it has one, then the shortcuts of the user.</summary>
	public ReadOnlyObservableCollection<SidebarShortcutViewModel> Shortcuts { get; }

	/// <summary>Gets a value indicating whether a project is in front, so that the sidebar shows its modes.</summary>
	public bool HasModes => _modes.Count > 0;

	/// <summary>Gets a value indicating whether the sidebar answers: not while the project in front is loading ([SHELL-STARTUP-LOAD]).</summary>
	public bool IsEnabled => _shell?.ActiveSession?.IsStarting != true;

	/// <summary>Gets the tooltip of the button that adds a shortcut.</summary>
	public string AddShortcutTooltip => _text["TombIDE.Shell.Sidebar.AddShortcut"];

	/// <summary>Asks for a program and adds it to the shortcuts.</summary>
	public IAsyncRelayCommand AddShortcutCommand { get; }

	/// <summary>
	/// Connects the region to the shell that it shows the modes of.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
	{
		_shell = shell;
		_shell.PropertyChanged += OnShellPropertyChanged;
		_shell.NavigationChanged += (_, _) => SelectCurrentMode();

		Rebuild();

		_initialLoad = LoadShortcutsAsync();
	}

	/// <summary>
	/// Moves a shortcut of the user to another place, as it is dragged: the list is changed at once, and kept.
	/// </summary>
	/// <param name="shortcut">The shortcut.</param>
	/// <param name="index">The place among the shortcuts of the user that it has afterwards.</param>
	/// <returns>A task that ends when the order is kept.</returns>
	public async Task MoveShortcutAsync(SidebarShortcutViewModel shortcut, int index)
	{
		if (!shortcut.IsEditable)
			return;

		await _initialLoad;

		IReadOnlyList<string> moved = SidebarShortcutRules.Move(_paths, shortcut.Path, index);

		if (moved.SequenceEqual(_paths, StringComparer.Ordinal))
			return;

		_paths = moved;

		RebuildShortcuts();

		await SaveShortcutsAsync();
	}

	/// <summary>
	/// Adds a program to the shortcuts. A program that is on the list already is refused.
	/// </summary>
	/// <param name="path">The program.</param>
	/// <returns><see langword="true"/> when it was added.</returns>
	public async Task<bool> AddShortcutAsync(string path)
	{
		// The list that the settings hold is read first, so that a change is made to it and not to an empty list.
		await _initialLoad;

		if (!SidebarShortcutRules.TryAdd(_paths, path, out IReadOnlyList<string> added))
		{
			await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text["TombIDE.Shell.Sidebar.DuplicateShortcut"]);

			return false;
		}

		_paths = added;

		RebuildShortcuts();

		await SaveShortcutsAsync();

		return true;
	}

	private async Task PickShortcutAsync()
	{
		PickerResult picked = await _dialogs.PickOpenFilesAsync(
			_shell,
			OpenFilePickerOptions.Default with
			{
				Title = _text["TombIDE.Shell.Sidebar.AddShortcutTitle"],
				Filters = [new FilePickerFilter(_text["TombIDE.Shell.Sidebar.AddShortcutFilter"], ["*.exe", "*.bat"])]
			});

		if (picked.FirstPath is { } program)
			_ = await AddShortcutAsync(program);
	}

	private async Task LoadShortcutsAsync()
	{
		IdeSettings settings = await _settings.LoadAsync();

		_paths = settings.SidebarShortcuts ?? _suite.Paths;

		RebuildShortcuts();
	}

	private async Task SaveShortcutsAsync()
	{
		try
		{
			_ = await _settings.UpdateAsync(current => current with { SidebarShortcuts = _paths });
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The shortcuts of the sidebar could not be saved.");
		}
	}

	private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(ShellViewModel.ActiveSession))
			return;

		if (_shell?.ActiveSession is { } session)
		{
			session.PropertyChanged -= OnSessionPropertyChanged;
			session.PropertyChanged += OnSessionPropertyChanged;
		}

		Rebuild();
	}

	private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ProjectSessionViewModel.IsStarting))
		{
			OnPropertyChanged(nameof(IsEnabled));
		}
		else if (e.PropertyName is nameof(ProjectSessionViewModel.ScriptNeedsAttention) or nameof(ProjectSessionViewModel.ScriptPulsePending))
		{
			ApplyAttention();
		}
		else if (e.PropertyName is nameof(ProjectSessionViewModel.Root) && ReferenceEquals(sender, _shell?.ActiveSession))
		{
			// FLEP lives in the project folder: a rename of the folder moves it.
			RebuildShortcuts();
		}
	}

	// The Script tile draws attention while the project in front says that the studio changed script files that nobody has looked at. It pulses once for each piece of new content: the pulse that
	// is pending is handed to the tile here, so a tile that is made again (another project came to the front and went back) shows its dot and does not pulse.
	private void ApplyAttention()
	{
		ProjectSessionViewModel? session = _shell?.ActiveSession;
		bool needsAttention = session?.ScriptNeedsAttention == true;

		foreach (SidebarModeViewModel mode in _modes.Where(static mode => mode.Id == ShellPageIds.Script))
		{
			mode.AttentionText = _text["TombIDE.Shell.Sidebar.NewContent"];
			mode.NeedsAttention = needsAttention;

			if (session is not null && needsAttention && session.TakeScriptPulse())
			{
				// A tile that pulsed before gets the false first, so that the view sees the change to true again.
				mode.PulseRequested = false;
				mode.PulseRequested = true;
			}
			else if (!needsAttention)
			{
				mode.PulseRequested = false;
			}
		}
	}

	private void Rebuild()
	{
		_modes.Clear();

		if (_shell?.ActiveSession is { } session)
		{
			foreach (string pageId in session.GetModePageIds())
			{
				_modes.Add(CreatePageMode(session, pageId));

				// The code editor takes the place after the Scripting Studio, where the engines that have plugins show the Plugin Manager.
				if (pageId == ShellPageIds.Script && session.Features.OpensScriptFolderInCodeEditor)
					_modes.Add(CreateCodeEditorMode(session));
			}
		}

		OnPropertyChanged(nameof(HasModes));
		OnPropertyChanged(nameof(IsEnabled));
		SelectCurrentMode();
		ApplyAttention();
		RebuildShortcuts();
	}

	private SidebarModeViewModel CreatePageMode(ProjectSessionViewModel session, string pageId)
	{
		string title = _text[session.GetPageTitleKey(pageId) ?? pageId];
		string label = _text[session.GetPageSidebarLabelKey(pageId) ?? session.GetPageTitleKey(pageId) ?? pageId];

		return new SidebarModeViewModel(pageId, label, title, session.GetPageIconKey(pageId) ?? string.Empty, new RelayCommand(() => _ = session.NavigateTo(pageId)));
	}

	private SidebarModeViewModel CreateCodeEditorMode(ProjectSessionViewModel session)
		=> new(
			CodeEditorModeId,
			_text["TombIDE.Shell.Modes.CodeEditor.Label"],
			_text["TombIDE.Shell.Modes.CodeEditor.Tooltip"],
			"Misc/ide-vscode",
			new AsyncRelayCommand(() => _shell is null ? Task.CompletedTask : _codeEditor.OpenFolderAsync(_shell, session.Session.Project.ScriptDirectory)));

	private void SelectCurrentMode()
	{
		ProjectSessionViewModel? session = _shell?.ActiveSession;
		string? current = session?.Navigation.Current is { } entry ? session.GetModeIdOfPage(entry.PageId) : null;

		foreach (SidebarModeViewModel mode in _modes)
			mode.IsSelected = mode.Id == current;
	}

	private void RebuildShortcuts()
	{
		_shortcuts.Clear();

		if (_shell?.ActiveSession is { } session && SidebarShortcutRules.FindFlep(session.Session.Project) is { } flep)
			_shortcuts.Add(new SidebarShortcutViewModel(flep, isFlep: true, Launch, remove: null));

		foreach (string path in _paths.Where(File.Exists))
			_shortcuts.Add(new SidebarShortcutViewModel(path, isFlep: false, Launch, Remove));
	}

	private void Launch(SidebarShortcutViewModel shortcut)
	{
		try
		{
			_starter.Start(shortcut.Path, [], Path.GetDirectoryName(shortcut.Path));
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The program {0} could not be started.", shortcut.Path);

			_ = _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Sidebar.StartFailed", shortcut.Name, exception.Message));
		}
	}

	private void Remove(SidebarShortcutViewModel shortcut)
	{
		_paths = SidebarShortcutRules.Remove(_paths, shortcut.Path);

		RebuildShortcuts();

		_ = SaveShortcutsAsync();
	}
}
