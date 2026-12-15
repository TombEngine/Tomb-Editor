using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Controls.FileTypes;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The page "File types" of the Options window: the program that opens <c>.prj2</c>, <c>.wad2</c> and <c>.trproj</c> files for the user now, and the action that gives the ticked types to
/// this copy of the suite. It is the shared page of every tool (<see cref="FileTypesView"/>); it owns no setting, and its action acts at once, so Apply and Cancel have nothing to do for it.
/// </summary>
internal sealed class FileTypesOptionsPage : IOptionsCustomPage
{
	private readonly ILocalizationService _localization;
	private readonly IFileTypesService _fileTypes;

	/// <summary>
	/// Initializes a new instance of the <see cref="FileTypesOptionsPage"/> class.
	/// </summary>
	/// <param name="fileTypes">The file types of the current user.</param>
	/// <param name="localization">The texts of the window.</param>
	public FileTypesOptionsPage(IFileTypesService fileTypes, ILocalizationService localization)
	{
		_fileTypes = fileTypes;
		_localization = localization;
	}

	/// <summary>
	/// Gets the id of the page.
	/// </summary>
	public const string PageId = "FileTypes";

	/// <inheritdoc/>
	public string Id => PageId;

	/// <inheritdoc/>
	public string Title => _localization["~TombIDE.Settings.Page.FileTypes"];

	/// <inheritdoc/>
	public IReadOnlyList<string> Keywords => [_localization["~TombIDE.Settings.FileTypes.Keywords"]];

	/// <inheritdoc/>
	public int Order => 92;

	/// <inheritdoc/>
	public bool HasChanges => false;

	/// <inheritdoc/>
	public bool IsPerUser => true;

	/// <inheritdoc/>
	public FrameworkElement CreateContent(OptionsViewModel owner)
	{
		_ = owner;

		// The model keys the localization it is given to its own texts, so it gets an instance of its own.
		var model = new FileTypesViewModel(_fileTypes, new LocalizationService());

		return new FileTypesView { DataContext = model, Margin = new Thickness(12.0) };
	}

	/// <inheritdoc/>
	public bool Search(string text)
		=> Title.Contains(text, StringComparison.OrdinalIgnoreCase)
			|| Keywords.Any(keyword => keyword.Contains(text, StringComparison.OrdinalIgnoreCase));

	/// <inheritdoc/>
	public Task<string?> ApplyAsync(CancellationToken cancellationToken)
		=> Task.FromResult<string?>(null);

	/// <inheritdoc/>
	public void Cancel()
	{ }
}
