using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.Toolkit.ColorSpaces;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using TombLib.Theming.Wpf;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// One line of the list of code colours: a theme, or the "automatic" line that takes the code colours of the window theme.
/// </summary>
/// <param name="Id">The id that the setting holds; empty for the automatic line.</param>
/// <param name="Label">The text of the line.</param>
/// <param name="Origin">The group of the line: where the theme comes from.</param>
/// <param name="Entry">The catalog entry of the theme, or <see langword="null"/> for the automatic line (the window theme decides, see <see cref="ThemePageViewModel"/>).</param>
internal sealed record ThemeEntry(string Id, string Label, string Origin, ThemeCatalogEntry? Entry);

/// <summary>
/// The model of the page of colour themes (plan T31, R9 slice I3b): the window theme (the shared theme picker, which previews live and stores nothing until Apply) and the code
/// colours of the editors, the list of themes grouped by where they come from with the one that is chosen but not applied. The automatic line takes the code colours of the
/// window theme that the picker shows, so the previews show the colours that the editors will have.
/// </summary>
internal sealed partial class ThemePageViewModel : ObservableObject, IDisposable
{
	private readonly AppThemeService _themes;

	[ObservableProperty]
	private ThemeEntry? _selectedEntry;

	/// <summary>
	/// Initializes a new instance of the <see cref="ThemePageViewModel"/> class.
	/// </summary>
	/// <param name="themes">The theme service, which has the catalog and reads the colours of an entry.</param>
	/// <param name="windowTheme">The picker of the window theme.</param>
	/// <param name="storedId">The id that the setting of the code colours holds.</param>
	/// <param name="localization">The texts.</param>
	public ThemePageViewModel(AppThemeService themes, ThemePickerViewModel windowTheme, string storedId, ILocalizationService localization)
	{
		_themes = themes;
		WindowTheme = windowTheme;
		StoredId = storedId;
		Localization = localization;

		windowTheme.PropertyChanged += HandleWindowThemeChanged;

		Reload();
	}

	/// <summary>
	/// Occurs when the chosen entry changed, or the window theme that the automatic line follows did, so the previews take the colours again.
	/// </summary>
	public event EventHandler? SelectionChanged;

	/// <summary>
	/// Gets the picker of the window theme, which the page hosts as the shared picker view.
	/// </summary>
	public ThemePickerViewModel WindowTheme { get; }

	/// <summary>
	/// Gets the id of the code colours that the setting holds now (empty for the automatic line).
	/// </summary>
	public string StoredId { get; private set; }

	/// <summary>
	/// Gets the texts.
	/// </summary>
	public ILocalizationService Localization { get; }

	/// <summary>
	/// Gets the title of the window theme section.
	/// </summary>
	public string WindowThemeTitle => Localization["~TombIDE.Settings.Theme.WindowTheme"];

	/// <summary>
	/// Gets the sentence above the window theme picker.
	/// </summary>
	public string WindowThemeDescription => Localization["~TombIDE.Settings.Theme.WindowThemeDescription"];

	/// <summary>
	/// Gets the title of the code colours section.
	/// </summary>
	public string CodeColoursTitle => Localization["~TombIDE.Settings.Theme.CodeColours"];

	/// <summary>
	/// Gets the sentence above the list of code colours.
	/// </summary>
	public string Description => Localization["~TombIDE.Settings.Theme.Description"];

	/// <summary>
	/// Gets the lines of the list, the automatic one first, then the themes by origin.
	/// </summary>
	public ObservableCollection<ThemeEntry> Entries { get; } = [];

	/// <summary>
	/// Gets the id of the chosen line (empty for the automatic line).
	/// </summary>
	public string SelectedId => SelectedEntry?.Id ?? string.Empty;

	/// <summary>
	/// Gets a value indicating whether the chosen code colours differ from what the setting holds.
	/// </summary>
	public bool HasCodeColourChanges => !string.Equals(SelectedId, StoredId, StringComparison.OrdinalIgnoreCase);

	/// <summary>
	/// Gets a value indicating whether the page holds a change: another window theme, or other code colours.
	/// </summary>
	public bool HasChanges => HasCodeColourChanges || WindowTheme.HasChanges;

	/// <summary>
	/// Gets the code theme that the previews show: the chosen one, or the one of the window theme that the picker shows.
	/// </summary>
	public ColorTheme? PreviewTheme => PreviewEntry is { } entry ? _themes.GetCodeTheme(entry) : null;

	/// <summary>
	/// Gets the editor colours that the previews show: those of the chosen theme, or of the window theme that the picker shows.
	/// </summary>
	public IReadOnlyDictionary<string, ArgbColor>? PreviewColors => PreviewEntry is { } entry ? _themes.GetEditorColors(entry) : null;

	// The entry whose code colours the previews show: the chosen theme, or for the automatic line the window theme of the picker (the one that is on screen, while the
	// picker has not shown its selection yet).
	private ThemeCatalogEntry? PreviewEntry
		=> SelectedEntry is { Id.Length: > 0 } chosen ? chosen.Entry : GetWindowEntry();

	/// <summary>
	/// Reads the list again (a theme file was added or removed), and keeps the chosen line when it is still there.
	/// </summary>
	public void Reload()
	{
		string keep = SelectedEntry?.Id ?? StoredId;
		ThemeCatalog catalog = _themes.Catalog;

		Entries.Clear();
		Entries.Add(new ThemeEntry(string.Empty, Localization["~TombIDE.Settings.Theme.Automatic"], Localization["~TombIDE.Settings.Theme.AutomaticGroup"], null));

		// The built-in themes of the window carry the code colours of two bundled ones, so only the bundled themes and the themes of the user are listed.
		foreach (ThemeCatalogEntry theme in catalog.Entries.Where(static theme => theme.Source != ThemeSource.BuiltIn).OrderBy(static theme => theme.Source == ThemeSource.Bundled ? 0 : 1).ThenBy(static theme => theme.Origin, StringComparer.CurrentCultureIgnoreCase).ThenBy(static theme => theme.Label, StringComparer.CurrentCultureIgnoreCase))
			Entries.Add(new ThemeEntry(theme.Id, theme.Label, theme.Source == ThemeSource.Bundled ? theme.Origin : Localization["~TombIDE.Settings.Theme.YourThemes"], theme));

		KeepMissing(keep);

		SelectedEntry = Entries.FirstOrDefault(entry => string.Equals(entry.Id, keep, StringComparison.OrdinalIgnoreCase)) ?? Entries[0];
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
		OnPropertyChanged(nameof(HasCodeColourChanges));
	}

	/// <summary>
	/// Stops following the picker of the window theme.
	/// </summary>
	public void Dispose()
		=> WindowTheme.PropertyChanged -= HandleWindowThemeChanged;

	// A stored theme that the catalog has not (its file is gone or does not read) stays a line of its own, so the page does not read it as a change to the automatic theme and Apply does not
	// erase the choice of the user.
	private void KeepMissing(string id)
	{
		if (id.Length == 0 || Entries.Any(entry => string.Equals(entry.Id, id, StringComparison.OrdinalIgnoreCase)))
			return;

		Entries.Add(new ThemeEntry(id, Localization.Format("~TombIDE.Settings.Theme.Missing", id), Localization["~TombIDE.Settings.Theme.AutomaticGroup"], null));
	}

	private ThemeCatalogEntry? GetWindowEntry()
		=> WindowTheme.SelectedItem is { IsMissing: false } item && _themes.Catalog.Find(item.Id) is { } entry ? entry : _themes.Current;

	private void HandleWindowThemeChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ThemePickerViewModel.HasChanges))
			OnPropertyChanged(nameof(HasChanges));

		if (e.PropertyName != nameof(ThemePickerViewModel.SelectedItem))
			return;

		// The automatic line shows the code colours of the window theme that the picker has selected.
		if (SelectedId.Length == 0)
		{
			OnPropertyChanged(nameof(PreviewTheme));
			OnPropertyChanged(nameof(PreviewColors));
			SelectionChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	partial void OnSelectedEntryChanged(ThemeEntry? value)
	{
		OnPropertyChanged(nameof(SelectedId));
		OnPropertyChanged(nameof(HasChanges));
		OnPropertyChanged(nameof(HasCodeColourChanges));
		OnPropertyChanged(nameof(PreviewTheme));
		OnPropertyChanged(nameof(PreviewColors));
		SelectionChanged?.Invoke(this, EventArgs.Empty);
	}
}
