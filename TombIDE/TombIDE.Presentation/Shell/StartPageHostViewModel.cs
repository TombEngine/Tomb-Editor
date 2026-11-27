using CommunityToolkit.Mvvm.ComponentModel;
using System;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Presentation.StartPage;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The pages of the start host.
/// </summary>
public enum StartPageKind
{
	/// <summary>The start page: the open and recent projects (step 5.1).</summary>
	Home,

	/// <summary>The page that creates a new project (steps 5.2).</summary>
	NewProject,

	/// <summary>The page that imports a game folder as a project (step 5.3).</summary>
	ImportProject
}

/// <summary>
/// What the main region shows while no project is in front: the host of the start pages (phase 5). The start page is built (step 5.1); New Project and Import Project show a placeholder under
/// their heading until steps 5.2 and 5.3 replace it.
/// </summary>
public sealed class StartPageHostViewModel : ObservableObject
{
	private StartPageKind _kind;

	private readonly Func<NewProjectViewModel> _createNewProject;
	private readonly Func<ImportProjectViewModel> _createImportProject;

	private ShellViewModel? _shell;
	private NewProjectViewModel? _newProject;
	private ImportProjectViewModel? _importProject;
	private object? _current;

	/// <summary>
	/// Creates the host.
	/// </summary>
	/// <param name="home">The start page.</param>
	/// <param name="createNewProject">Makes the page that creates a new project; every visit starts a fresh one, unless a project is being created.</param>
	/// <param name="createImportProject">Makes the page that imports a game folder; every visit starts a fresh one, unless a project is being imported.</param>
	public StartPageHostViewModel(StartPageViewModel home, Func<NewProjectViewModel> createNewProject, Func<ImportProjectViewModel> createImportProject)
	{
		Home = home;
		_createNewProject = createNewProject;
		_createImportProject = createImportProject;
		_current = home;
	}

	/// <summary>Gets the start page: the open and recent projects.</summary>
	public StartPageViewModel Home { get; }

	/// <summary>Gets the page that the host shows (a view model that the data templates map to its view), or <see langword="null"/> for a page that is not built yet.</summary>
	public object? Current
	{
		get => _current;
		private set
		{
			object? previous = _current;

			if (!SetProperty(ref _current, value))
				return;

			// Back is disabled while the page that is shown works: the host tells the shell when that changes.
			if (previous is SetupPageViewModelBase before)
				before.PropertyChanged -= OnPagePropertyChanged;

			if (value is SetupPageViewModelBase after)
				after.PropertyChanged += OnPagePropertyChanged;
		}
	}

	private void OnPagePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(SetupPageViewModelBase.IsBusy))
			OnPropertyChanged(nameof(CanLeave));
	}

	/// <summary>Gets a value indicating whether the page that is shown can be left: nothing is being created or imported.</summary>
	public bool CanLeave => _current is not SetupPageViewModelBase { CanLeave: false };

	/// <summary>
	/// Connects the pages of the host to the shell.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
	{
		_shell = shell;

		Home.Attach(shell);
	}

	/// <summary>Gets the page that the host shows.</summary>
	public StartPageKind Kind
	{
		get => _kind;
		private set => SetProperty(ref _kind, value);
	}

	/// <summary>
	/// Shows a page of the host.
	/// </summary>
	/// <param name="kind">The page.</param>
	public void Show(StartPageKind kind)
	{
		Kind = kind;

		switch (kind)
		{
			case StartPageKind.Home:
				Current = Home;

				// The page of the projects is read again each time it is shown: a project file may be gone, or another process may have changed the list.
				_ = Home.RefreshAsync();
				break;

			case StartPageKind.NewProject:
				if (_newProject is not { IsBusy: true })
				{
					_newProject = _createNewProject();
					_newProject.Attach(_shell ?? throw new InvalidOperationException("The start host is not attached to the shell."));

					_ = _newProject.LoadAsync();
				}

				Current = _newProject;
				break;

			default:
				// The Import Project page needs the program that the user picked: ShowImport makes it.
				Current = _importProject;
				break;
		}

		OnPropertyChanged(nameof(CanLeave));
	}

	/// <summary>
	/// Shows the page that imports the game folder of a program that the user picked. A page that is importing a project is kept.
	/// </summary>
	/// <param name="executablePath">The program that the user picked.</param>
	public void ShowImport(string executablePath)
	{
		if (_importProject is not { IsBusy: true })
		{
			_importProject = _createImportProject();
			_importProject.Attach(_shell ?? throw new InvalidOperationException("The start host is not attached to the shell."));

			_ = _importProject.LoadAsync(executablePath);
		}

		Kind = StartPageKind.ImportProject;
		Current = _importProject;

		OnPropertyChanged(nameof(CanLeave));
	}
}
