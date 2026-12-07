using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.Toolkit.ColorSpaces;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using TombLib.Theming.Wpf;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// One line of the list of colour themes: a theme, or the "automatic" line that follows the palette of the window.
/// </summary>
/// <param name="Id">The id that the setting holds; empty for the automatic line.</param>
/// <param name="Label">The text of the line.</param>
/// <param name="Origin">The group of the line: where the theme comes from.</param>
/// <param name="Entry">The catalog entry of the theme, or the entry whose code colours the automatic line takes now.</param>
internal sealed record ThemeEntry(string Id, string Label, string Origin, ThemeCatalogEntry? Entry);

/// <summary>
/// The model of the page of colour themes (plan T31, phase 8): the list of the themes grouped by where they come from, the one that is chosen but not applied, and the
/// problems of the theme files of the user.
/// </summary>
internal sealed partial class ThemePageViewModel : ObservableObject
{
	private readonly AppThemeService _themes;
	private readonly Func<ThemeCatalogEntry?> _automatic;

	[ObservableProperty]
	private ThemeEntry? _selectedEntry;

	/// <summary>
	/// Initializes a new instance of the <see cref="ThemePageViewModel"/> class.
	/// </summary>
	/// <param name="themes">The theme service, which has the catalog and reads the colours of an entry.</param>
	/// <param name="automatic">Gives the theme whose code colours the automatic line takes: the window theme.</param>
	/// <param name="storedId">The id that the setting holds.</param>
	/// <param name="localization">The texts.</param>
	public ThemePageViewModel(AppThemeService themes, Func<ThemeCatalogEntry?> automatic, string storedId, ILocalizationService localization)
	{
		_themes = themes;
		_automatic = automatic;
		StoredId = storedId;
		Localization = localization;

		Reload();
	}

	/// <summary>
	/// Occurs when the chosen entry changed, so the previews take its colours.
	/// </summary>
	public event EventHandler? SelectionChanged;

	/// <summary>
	/// Gets the id of the theme that the setting holds now (empty for the automatic line).
	/// </summary>
	public string StoredId { get; private set; }

	/// <summary>
	/// Gets the texts.
	/// </summary>
	public ILocalizationService Localization { get; }

	/// <summary>
	/// Gets the sentence above the list.
	/// </summary>
	public string Description => Localization["~TombIDE.Settings.Theme.Description"];

	/// <summary>
	/// Gets the lines of the list, the automatic one first, then the themes by origin.
	/// </summary>
	public ObservableCollection<ThemeEntry> Entries { get; } = [];

	/// <summary>
	/// Gets the problems of the theme files, one text for each.
	/// </summary>
	public ObservableCollection<string> Issues { get; } = [];

	/// <summary>
	/// Gets a value indicating whether a theme file has a problem.
	/// </summary>
	public bool HasIssues => Issues.Count > 0;

	/// <summary>
	/// Gets the id of the chosen line (empty for the automatic line).
	/// </summary>
	public string SelectedId => SelectedEntry?.Id ?? string.Empty;

	/// <summary>
	/// Gets a value indicating whether the chosen line differs from what the setting holds.
	/// </summary>
	public bool HasChanges => !string.Equals(SelectedId, StoredId, StringComparison.OrdinalIgnoreCase);

	/// <summary>
	/// Reads the list again (a theme file was added or removed), and keeps the chosen line when it is still there.
	/// </summary>
	public void Reload()
	{
		string keep = SelectedEntry?.Id ?? StoredId;
		ThemeCatalog catalog = _themes.Catalog;

		Entries.Clear();
		Entries.Add(new ThemeEntry(string.Empty, Localization["~TombIDE.Settings.Theme.Automatic"], Localization["~TombIDE.Settings.Theme.AutomaticGroup"], _automatic()));

		// The built-in themes of the window carry the code colours of two bundled ones, so only the bundled themes and the themes of the user are listed.
		foreach (ThemeCatalogEntry theme in catalog.Entries.Where(static theme => theme.Source != ThemeSource.BuiltIn).OrderBy(static theme => theme.Source == ThemeSource.Bundled ? 0 : 1).ThenBy(static theme => theme.Origin, StringComparer.CurrentCultureIgnoreCase).ThenBy(static theme => theme.Label, StringComparer.CurrentCultureIgnoreCase))
			Entries.Add(new ThemeEntry(theme.Id, theme.Label, theme.Source == ThemeSource.Bundled ? theme.Origin : Localization["~TombIDE.Settings.Theme.YourThemes"], theme));

		KeepMissing(keep);

		Issues.Clear();

		foreach (ThemeFileIssue issue in catalog.Issues)
			Issues.Add(issue.Line > 0 ? $"{Path.GetFileName(issue.File)} ({issue.Line}:{issue.Column}): {issue.Message}" : $"{Path.GetFileName(issue.File)}: {issue.Message}");

		SelectedEntry = Entries.FirstOrDefault(entry => string.Equals(entry.Id, keep, StringComparison.OrdinalIgnoreCase)) ?? Entries[0];

		OnPropertyChanged(nameof(HasIssues));
	}

	/// <summary>
	/// Makes the stored id the chosen line again (Cancel, or a write).
	/// </summary>
	/// <param name="storedId">The id that the setting holds now.</param>
	public void Rebase(string storedId)
	{
		StoredId = storedId;
		KeepMissing(storedId);
		SelectedEntry = Entries.FirstOrDefault(entry => string.Equals(entry.Id, storedId, StringComparison.OrdinalIgnoreCase)) ?? Entries[0];

		OnPropertyChanged(nameof(HasChanges));
	}

	// A stored theme that the catalog has not (its file is gone or does not read) stays a line of its own, so the page does not read it as a change to the automatic theme and Apply does not
	// erase the choice of the user.
	private void KeepMissing(string id)
	{
		if (id.Length == 0 || Entries.Any(entry => string.Equals(entry.Id, id, StringComparison.OrdinalIgnoreCase)))
			return;

		Entries.Add(new ThemeEntry(id, Localization.Format("~TombIDE.Settings.Theme.Missing", id), Localization["~TombIDE.Settings.Theme.AutomaticGroup"], _automatic()));
	}

	partial void OnSelectedEntryChanged(ThemeEntry? value)
	{
		OnPropertyChanged(nameof(SelectedId));
		OnPropertyChanged(nameof(HasChanges));
		SelectionChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Gets the code theme that the previews show: the chosen one, or the one that the window theme takes.
	/// </summary>
	public ColorTheme? PreviewTheme => SelectedEntry?.Entry is { } entry ? _themes.GetCodeTheme(entry) : null;

	/// <summary>
	/// Gets the editor colours that the previews show: those of the chosen theme, or of the one that the window theme takes.
	/// </summary>
	public IReadOnlyDictionary<string, ArgbColor>? PreviewColors => SelectedEntry?.Entry is { } entry ? _themes.GetEditorColors(entry) : null;
}
