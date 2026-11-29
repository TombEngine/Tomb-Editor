using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;

namespace TombIDE.Presentation.Rename;

/// <summary>
/// The shared rename dialog of the new TombIDE (design V06, V15; plan step 5.4): one name field with its inline validation line, then the sections that show what follows from the name
/// (the files and folders that are renamed with it, with a live preview) and the options of the rename. Rename Project and, in step 6.4, Rename Level derive from it; the view is the same.
/// </summary>
/// <remarks>
/// <para>
/// The muted help line under the name box turns into the error when the name is not valid, so that the dialog never changes its height while the user types. OK is disabled while the name
/// is not valid, and while nothing would change. The dialog closes with <see langword="true"/> when the user accepts; the derived class says what was chosen.
/// </para>
/// <para>
/// A derived class implements <see cref="ValidateName"/> (the error for a name, or <see langword="null"/>) and <see cref="Refresh"/> (the sections after a change of the name or of an
/// option), and builds its sections in its constructor through <see cref="AddSection"/>.
/// </para>
/// </remarks>
public abstract class RenameDialogViewModel : DialogViewModelBase<bool>
{
	private readonly string _initialName;
	private readonly List<RenameSectionViewModel> _sections = [];

	private string _name;
	private string _help;
	private string? _error;

	/// <summary>
	/// Creates the dialog.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="title">The title of the dialog window.</param>
	/// <param name="initialName">The name that the dialog opens with (the current name), which the view selects.</param>
	/// <param name="help">The muted line under the name box while the name is valid.</param>
	protected RenameDialogViewModel(Localizer text, string title, string initialName, string help)
		: base(dismissedResult: false)
	{
		_initialName = initialName;
		_name = initialName;
		_help = help;

		Title = title;
		AcceptText = text["TombIDE.Shell.Rename.Accept"];
		CancelText = text["TombIDE.Shell.Rename.Cancel"];
		NameLabel = text["TombIDE.Shell.Rename.NameLabel"];
	}

	/// <summary>Gets the label of the name box.</summary>
	public string NameLabel { get; }

	/// <summary>Gets the text that follows the name box (<c>.exe</c> for the launcher), or an empty text.</summary>
	public string NameSuffix { get; protected init; } = string.Empty;

	/// <summary>Gets a value indicating whether the dialog has a text after the name box.</summary>
	public bool HasNameSuffix => NameSuffix.Length > 0;

	/// <summary>Gets or sets the name that the user typed.</summary>
	public string Name
	{
		get => _name;
		set
		{
			if (!SetProperty(ref _name, value))
				return;

			Revalidate();
		}
	}

	/// <summary>Gets the line under the name box: the error when the name is not valid, otherwise the muted help.</summary>
	public string Line => _error ?? _help;

	/// <summary>Gets a value indicating whether <see cref="Line"/> is an error.</summary>
	public bool HasError => _error is not null;

	/// <summary>Gets the sections under the name box, in order.</summary>
	public IReadOnlyList<RenameSectionViewModel> Sections => _sections;

	/// <summary>Gets the name that the user typed, trimmed: what the rename is asked for.</summary>
	public string TrimmedName => _name.Trim();

	/// <summary>Gets a value indicating whether the name differs from the one that the dialog opened with.</summary>
	protected bool NameChanged => !string.Equals(TrimmedName, _initialName, StringComparison.Ordinal);

	/// <summary>
	/// Gets a value indicating whether accepting the dialog would change anything: the name, or an option. A dialog that changes nothing cannot be accepted.
	/// </summary>
	protected virtual bool HasChanges => NameChanged;

	/// <summary>
	/// Adds a section under the name box. A derived class calls it while it is created.
	/// </summary>
	/// <param name="section">The section.</param>
	protected void AddSection(RenameSectionViewModel section)
	{
		_sections.Add(section);

		section.Changed += (_, _) => Revalidate();
	}

	/// <summary>
	/// Checks a name.
	/// </summary>
	/// <param name="name">The name, trimmed.</param>
	/// <returns>The text of the error, or <see langword="null"/> when the name is valid.</returns>
	protected abstract string? ValidateName(string name);

	/// <summary>
	/// Updates the lines and previews of the sections after the name or an option changed.
	/// </summary>
	/// <param name="name">The name, trimmed.</param>
	/// <param name="isValid">Whether the name is valid.</param>
	protected abstract void Refresh(string name, bool isValid);

	/// <summary>
	/// Reads the name and the options again and refreshes the dialog. A derived class calls it once its sections exist.
	/// </summary>
	protected void Revalidate()
	{
		string name = TrimmedName;
		string? error = ValidateName(name);

		_error = error;

		Refresh(name, error is null);

		RaisePropertyChanged(nameof(Line));
		RaisePropertyChanged(nameof(HasError));
		RaiseCanAcceptChanged();
	}

	/// <inheritdoc/>
	protected override bool CanAcceptCore()
		=> _error is null && TrimmedName.Length > 0 && HasChanges;

	/// <inheritdoc/>
	protected override bool GetAcceptedResult()
		=> true;
}

/// <summary>
/// A section of the rename dialog: a title over the lines that show the names and files that follow the name, and the options.
/// </summary>
public sealed class RenameSectionViewModel : ObservableObject
{
	private readonly List<RenameLineViewModel> _lines = [];
	private readonly List<RenameOptionViewModel> _options = [];

	/// <summary>
	/// Creates the section.
	/// </summary>
	/// <param name="title">The title of the section.</param>
	public RenameSectionViewModel(string title)
		=> Title = title;

	/// <summary>Gets the title.</summary>
	public string Title { get; }

	/// <summary>Gets the lines that show what follows from the name.</summary>
	public IReadOnlyList<RenameLineViewModel> Lines => _lines;

	/// <summary>Gets the options of the rename.</summary>
	public IReadOnlyList<RenameOptionViewModel> Options => _options;

	/// <summary>Raised when an option was changed by the user.</summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Adds a line.
	/// </summary>
	/// <param name="line">The line.</param>
	/// <returns>The line.</returns>
	public RenameLineViewModel Add(RenameLineViewModel line)
	{
		_lines.Add(line);

		return line;
	}

	/// <summary>
	/// Adds an option.
	/// </summary>
	/// <param name="option">The option.</param>
	/// <returns>The option.</returns>
	public RenameOptionViewModel Add(RenameOptionViewModel option)
	{
		_options.Add(option);

		option.Toggled += (_, _) => Changed?.Invoke(this, EventArgs.Empty);

		return option;
	}
}

/// <summary>
/// A line of a section: the text, and a muted note under it.
/// </summary>
public sealed class RenameLineViewModel : ObservableObject
{
	private string _text;

	/// <summary>
	/// Creates the line.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="note">The muted note under the text, or an empty text.</param>
	public RenameLineViewModel(string text, string note = "")
	{
		_text = text;
		Note = note;
	}

	/// <summary>Gets or sets the text.</summary>
	public string Text
	{
		get => _text;
		set => SetProperty(ref _text, value);
	}

	/// <summary>Gets the muted note under the text.</summary>
	public string Note { get; }

	/// <summary>Gets a value indicating whether the line has a note.</summary>
	public bool HasNote => Note.Length > 0;
}

/// <summary>
/// An option of the rename: a check box with a live preview of what it does, or, when the option cannot be used, the reason in its place.
/// </summary>
public sealed class RenameOptionViewModel : ObservableObject
{
	private bool _isChecked;
	private string _preview = string.Empty;
	private string _unavailableReason = string.Empty;

	/// <summary>
	/// Creates the option.
	/// </summary>
	/// <param name="label">The label of the check box.</param>
	/// <param name="isChecked">Whether the option is on.</param>
	public RenameOptionViewModel(string label, bool isChecked)
	{
		Label = label;
		_isChecked = isChecked;
	}

	/// <summary>Gets the label of the check box.</summary>
	public string Label { get; }

	/// <summary>Gets or sets a value indicating whether the option is on. An option that is not available is off.</summary>
	public bool IsChecked
	{
		get => _isChecked && !IsUnavailable;
		set
		{
			if (!SetProperty(ref _isChecked, value))
				return;

			Toggled?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>Gets or sets what the option does with the current name (a line of the form "old -> new"), shown under the check box while it is on.</summary>
	public string Preview
	{
		get => _preview;
		set => SetProperty(ref _preview, value);
	}

	/// <summary>Gets or sets why the option cannot be used, or an empty text. The check box is disabled and the reason replaces the preview.</summary>
	public string UnavailableReason
	{
		get => _unavailableReason;
		set
		{
			if (!SetProperty(ref _unavailableReason, value))
				return;

			OnPropertyChanged(nameof(IsUnavailable));
			OnPropertyChanged(nameof(IsAvailable));
			OnPropertyChanged(nameof(IsChecked));
		}
	}

	/// <summary>Gets a value indicating whether the option cannot be used.</summary>
	public bool IsUnavailable => _unavailableReason.Length > 0;

	/// <summary>Gets a value indicating whether the option can be used.</summary>
	public bool IsAvailable => !IsUnavailable;

	/// <summary>Raised when the user turned the option on or off.</summary>
	public event EventHandler? Toggled;
}
