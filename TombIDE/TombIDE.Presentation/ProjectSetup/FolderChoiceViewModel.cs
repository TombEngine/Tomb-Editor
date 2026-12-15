using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Threading.Tasks;
using System.Windows.Input;

namespace TombIDE.Presentation.ProjectSetup;

/// <summary>
/// A row of the settings sheet that chooses a folder: the one that the project makes by default, or a different folder that the user types or browses for (design V04: "Store newly created Levels
/// inside the project folder (Default)" or "Use a different "Levels" location", with the path box and Browse, which are disabled while the default is chosen).
/// </summary>
public sealed class FolderChoiceViewModel : ObservableObject
{
	private readonly Func<string, Task<string?>> _pickFolderAsync;
	private readonly Action _changed;

	private bool _useCustom;
	private string _customPath = string.Empty;
	private string _error = string.Empty;

	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="title">The title of the setting ("Levels location").</param>
	/// <param name="description">The line under the title.</param>
	/// <param name="defaultLabel">The label of the radio button for the default folder.</param>
	/// <param name="customLabel">The label of the radio button for another folder.</param>
	/// <param name="pickFolderAsync">Asks the user for a folder, starting in the folder that it is given; returns <see langword="null"/> when the user cancels.</param>
	/// <param name="changed">Called when the choice or the path changed, so that the page checks the sheet again.</param>
	public FolderChoiceViewModel(string title, string description, string defaultLabel, string customLabel, Func<string, Task<string?>> pickFolderAsync, Action changed)
	{
		Title = title;
		Description = description;
		DefaultLabel = defaultLabel;
		CustomLabel = customLabel;
		_pickFolderAsync = pickFolderAsync;
		_changed = changed;

		BrowseCommand = new AsyncRelayCommand(BrowseAsync);
	}

	/// <summary>Gets the title of the setting.</summary>
	public string Title { get; }

	/// <summary>Gets the line under the title.</summary>
	public string Description { get; }

	/// <summary>Gets the label of the radio button for the default folder.</summary>
	public string DefaultLabel { get; }

	/// <summary>Gets the label of the radio button for another folder.</summary>
	public string CustomLabel { get; }

	/// <summary>Gets or sets a value indicating whether another folder than the default one is used.</summary>
	public bool UseCustom
	{
		get => _useCustom;
		set
		{
			if (!SetProperty(ref _useCustom, value))
				return;

			OnPropertyChanged(nameof(UseDefault));
			_changed();
		}
	}

	/// <summary>Gets or sets a value indicating whether the default folder is used (the other radio button).</summary>
	public bool UseDefault
	{
		get => !_useCustom;
		set => UseCustom = !value;
	}

	/// <summary>Gets or sets the folder that the user typed or browsed for.</summary>
	public string CustomPath
	{
		get => _customPath;
		set
		{
			if (!SetProperty(ref _customPath, value))
				return;

			_changed();
		}
	}

	/// <summary>Gets what is wrong with the chosen folder, or an empty text. The page sets it while it checks the sheet.</summary>
	public string Error
	{
		get => _error;
		internal set
		{
			if (SetProperty(ref _error, value))
				OnPropertyChanged(nameof(HasError));
		}
	}

	/// <summary>Gets a value indicating whether the chosen folder has an error.</summary>
	public bool HasError => _error.Length > 0;

	/// <summary>Gets the folder that was chosen, or <see langword="null"/> for the default one.</summary>
	public string? Value => _useCustom ? _customPath.Trim() : null;

	/// <summary>Asks the user for the folder.</summary>
	public ICommand BrowseCommand { get; }

	private async Task BrowseAsync()
	{
		string? folder = await _pickFolderAsync(_customPath);

		if (folder is null)
			return;

		CustomPath = folder;
	}
}
