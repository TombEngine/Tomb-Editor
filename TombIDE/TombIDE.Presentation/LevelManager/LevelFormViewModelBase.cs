using CommunityToolkit.Mvvm.Input;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Headings;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// What the New Level and Import Level pages have in common (sub-pages of the Level Manager): the heading "Level Manager &gt; New Level" with its Back, the
/// level name and the name of its data file (derived from the name until the user asks for another), the shared Script section, the summary line over the footer, and the way back to the list
/// with the new level selected.
/// </summary>
public abstract class LevelFormViewModelBase : OperationPageViewModelBase
{
	private string _levelName = string.Empty;
	private bool _useCustomFileName;
	private string _customFileName = string.Empty;
	private string _nameError = string.Empty;
	private string _fileNameError = string.Empty;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The project that the page adds a level to.</param>
	/// <param name="services">What the page needs from the application.</param>
	/// <param name="titleKey">The key of the title of the page, the last crumb of the heading.</param>
	protected LevelFormViewModelBase(ProjectSessionViewModel session, LevelManagerServices services, string titleKey)
		: base(
			services.Text,
			_ => new SubPageHeadingViewModel(session, services.Text, services.Shortcuts, [services.Text["TombIDE.Shell.Modes.Levels.Title"], services.Text[titleKey]]))
	{
		Session = session;
		Services = services;
		Errors = new LevelErrorText(services.Text);
		Script = new ScriptSectionViewModel(session.Session.Project, services.Text, services.Starter, services.Prompts);

		Script.Changed += (_, _) => Revalidate();

		CancelCommand = new RelayCommand(CancelOrLeave);
	}

	/// <summary>Gets the project that the page adds a level to.</summary>
	public ProjectSessionViewModel Session { get; }

	/// <summary>Gets the shared Script section.</summary>
	public ScriptSectionViewModel Script { get; }

	/// <summary>Gets or sets the name of the level, as the user types it.</summary>
	public string LevelName
	{
		get => _levelName;
		set
		{
			if (!SetProperty(ref _levelName, value))
				return;

			OnNameChanged();
			Revalidate();
		}
	}

	/// <summary>Gets or sets a value indicating whether the data file has a name of its own and not the one that follows the name of the level.</summary>
	public bool UseCustomFileName
	{
		get => _useCustomFileName;
		set
		{
			if (!SetProperty(ref _useCustomFileName, value))
				return;

			if (value && _customFileName.Length == 0)
				_customFileName = DerivedFileName;

			OnPropertyChanged(nameof(CustomFileName));
			OnPropertyChanged(nameof(FileNameText));
			OnPropertyChanged(nameof(IsFileNameDerived));

			Revalidate();
		}
	}

	/// <summary>Gets a value indicating whether the data file has the name that follows the name of the level: its box is read only and says so.</summary>
	public bool IsFileNameDerived => !_useCustomFileName;

	/// <summary>Gets or sets the name that the user typed for the data file.</summary>
	public string CustomFileName
	{
		get => _customFileName;
		set
		{
			if (!SetProperty(ref _customFileName, value))
				return;

			OnPropertyChanged(nameof(FileNameText));

			Revalidate();
		}
	}

	/// <summary>Gets or sets the text of the box of the data file name: the name that follows the level name while the custom name is off (the box is read only then), the custom name otherwise.</summary>
	public string FileNameText
	{
		get => _useCustomFileName ? _customFileName : DerivedFileName;
		set
		{
			if (_useCustomFileName)
				CustomFileName = value;
		}
	}

	/// <summary>Gets the name of the data file of the level, without its extension, as the pages hand it to Core.</summary>
	public string DataFileName => _useCustomFileName ? _customFileName.Trim() : DerivedFileName;

	/// <summary>Gets what is wrong with the name of the level, or an empty text.</summary>
	public string NameError
	{
		get => _nameError;
		private set
		{
			if (SetProperty(ref _nameError, value))
				OnPropertyChanged(nameof(HasNameError));
		}
	}

	/// <summary>Gets a value indicating whether the name of the level has an error.</summary>
	public bool HasNameError => _nameError.Length > 0;

	/// <summary>Gets what is wrong with the custom name of the data file, or an empty text.</summary>
	public string FileNameError
	{
		get => _fileNameError;
		private set
		{
			if (SetProperty(ref _fileNameError, value))
				OnPropertyChanged(nameof(HasFileNameError));
		}
	}

	/// <summary>Gets a value indicating whether the custom name of the data file has an error.</summary>
	public bool HasFileNameError => _fileNameError.Length > 0;

	/// <summary>Gets the text of the primary button of the footer.</summary>
	public abstract string SubmitText { get; }

	/// <summary>Gets a value indicating whether the primary button can run: the sheet is valid and nothing runs.</summary>
	public abstract bool CanSubmit { get; }

	/// <summary>Cancels what runs, or goes back to the list.</summary>
	public ICommand CancelCommand { get; }

	/// <summary>Gets what the pages need from the application.</summary>
	protected LevelManagerServices Services { get; }

	/// <summary>Gets the describer of what went wrong with a level.</summary>
	protected LevelErrorText Errors { get; }

	/// <summary>Gets the project as it is now: a page runs for a long time, and the project can be renamed meanwhile.</summary>
	protected Project CurrentProject()
		=> Session.Session.Project;

	private string DerivedFileName
		=> LevelNames.ValidateDataFileName(LevelNames.SuggestDataFileName(LevelNames.ValidateName(_levelName) ?? string.Empty)) ?? string.Empty;

	/// <summary>
	/// Called when the name of the level changed, before the sheet is checked again.
	/// </summary>
	protected virtual void OnNameChanged()
	{ }

	/// <summary>
	/// Checks the sheet again: the problem under each field, the summary line, and what the buttons can do.
	/// </summary>
	protected void Revalidate()
	{
		string name = LevelNames.ValidateName(_levelName) ?? string.Empty;

		NameError = name.Length == 0 ? string.Empty : CheckName(name);

		OnPropertyChanged(nameof(FileNameText));
		OnPropertyChanged(nameof(DataFileName));

		FileNameError = !_useCustomFileName ? string.Empty : CheckFileName(_customFileName);

		Script.SetDataFileName(DataFileName);

		UpdateSummary();

		OnPropertyChanged(nameof(CanSubmit));
		OnValidated();
	}

	/// <summary>
	/// Checks the name of the level, which Core has cleaned of the characters that a path and a script cannot have.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>What is wrong with it, or an empty text.</returns>
	protected virtual string CheckName(string name)
	{
		if (!LevelNames.IsPlainText(name))
			return Errors.Describe(new LevelOperationException(LevelProblem.NameNotPlainText, name, string.Empty));

		return CurrentProject().Document.Levels.Any(level => string.Equals(level.Name, name, StringComparison.OrdinalIgnoreCase))
			? Errors.Describe(new LevelOperationException(LevelProblem.NameInUse, name, string.Empty))
			: string.Empty;
	}

	/// <summary>
	/// Checks the custom name of the data file.
	/// </summary>
	/// <param name="fileName">The name that the user typed.</param>
	/// <returns>What is wrong with it, or an empty text.</returns>
	protected string CheckFileName(string fileName)
	{
		string? cleaned = LevelNames.ValidateDataFileName(fileName);

		if (cleaned is null)
			return fileName.Length == 0 ? string.Empty : Errors.Describe(new LevelOperationException(LevelProblem.InvalidDataFileName, fileName, string.Empty));

		return LevelNames.IsPlainText(cleaned) ? string.Empty : Errors.Describe(new LevelOperationException(LevelProblem.DataFileNameNotPlainText, cleaned, string.Empty));
	}

	/// <summary>
	/// Gets a value indicating whether the name and the data file name that the user chose can be used: both are there and none has an error.
	/// </summary>
	protected bool NamesAreValid
		=> LevelNames.ValidateName(_levelName) is not null && _nameError.Length == 0 && DataFileName.Length > 0 && _fileNameError.Length == 0 && Script.IsAmbientSoundValid;

	/// <summary>
	/// Writes the line over the footer: what the primary button will do.
	/// </summary>
	protected abstract void UpdateSummary();

	/// <summary>
	/// Called after the sheet was checked, so that the page refreshes its commands.
	/// </summary>
	protected virtual void OnValidated()
	{ }

	/// <inheritdoc/>
	protected override void Leave()
		=> _ = Session.GoBack();

	/// <summary>
	/// Asks the Scripting Studio of the project to register the new level in the scripts. A studio that cannot do it, or only a part of it, does not undo the level: the user is told, and adds the rest by hand.
	/// </summary>
	/// <param name="registration">What Core made of the choice of the user, or <see langword="null"/> when the level is not added to the scripts.</param>
	/// <param name="levelName">The name of the level.</param>
	/// <returns>A task that ends when the studio answered.</returns>
	protected async Task RegisterInScriptsAsync(ScriptRegistration? registration, string levelName)
	{
		string? problem = await LevelScriptSteps.RegisterAsync(Session, registration) switch
		{
			{ Failure: { } failure } => Text.Format("TombIDE.Shell.LevelManager.Script.RegisterFailed", levelName, failure.Message),
			{ ChangedNothing: true } => Text.Format("TombIDE.Shell.Extensions.Levels.ScriptNoPlace", levelName),
			{ IsIncomplete: true } => Text.Format("TombIDE.Shell.Extensions.Levels.ScriptIncomplete", levelName),
			_ => null
		};

		if (problem is not null)
			await Services.Prompts.ShowErrorAsync(Text["TombIDE.Shell.Title"], problem);
	}

	/// <summary>
	/// Goes back to the Level Manager with a level selected: the list is read again first, so that the page that comes back already shows the new level.
	/// </summary>
	/// <param name="level">The level that the page added.</param>
	/// <returns>A task that ends when the Level Manager is shown.</returns>
	protected async Task ShowInListAsync(ProjectLevel level)
	{
		if (Session.GetPage(ShellPageIds.Levels) is LevelManagerPageViewModel page)
			await page.List.ReloadAsync(select: level);

		// The level is made: the operation is over, and a page whose operation runs cannot be left.
		EndOperation();

		_ = Session.GoBack();
	}
}
