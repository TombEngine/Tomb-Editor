using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.Toolkit.ColorSpaces;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using TombLib.Theming.Wpf;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The model of the page "Theme" (F43): the shared theme picker, whose one theme colors the whole window, the editors and the code, and the code colors of the selected
/// line, which the previews beside the list show before the theme is applied.
/// </summary>
internal sealed partial class ThemePageViewModel : ObservableObject, IDisposable
{
	private readonly AppThemeService _themes;

	/// <summary>
	/// Initializes a new instance of the <see cref="ThemePageViewModel"/> class.
	/// </summary>
	/// <param name="themes">The theme service, which has the catalog and reads the colors of an entry.</param>
	/// <param name="picker">The theme picker.</param>
	/// <param name="localization">The texts.</param>
	public ThemePageViewModel(AppThemeService themes, ThemePickerViewModel picker, ILocalizationService localization)
	{
		_themes = themes;
		Picker = picker;
		Localization = localization;

		picker.PropertyChanged += HandlePickerChanged;
	}

	/// <summary>
	/// Occurs when the selected line changed, so the previews take its colors.
	/// </summary>
	public event EventHandler? SelectionChanged;

	/// <summary>
	/// Gets the theme picker, which the page shows as a list.
	/// </summary>
	public ThemePickerViewModel Picker { get; }

	/// <summary>
	/// Gets the texts.
	/// </summary>
	public ILocalizationService Localization { get; }

	/// <summary>
	/// Gets the sentence at the top of the page.
	/// </summary>
	public string Description => Localization["~TombIDE.Settings.Theme.WindowThemeDescription"];

	/// <summary>
	/// Gets a value indicating whether another theme than the stored one is selected.
	/// </summary>
	public bool HasChanges => Picker.HasChanges;

	/// <summary>
	/// Gets the code theme that the previews show: the one of the selected line, or of the theme on screen for the "missing" line.
	/// </summary>
	public ColorTheme? PreviewTheme => PreviewEntry is { } entry ? _themes.GetCodeTheme(entry) : null;

	/// <summary>
	/// Gets the editor colors that the previews show, of the same theme as <see cref="PreviewTheme"/>.
	/// </summary>
	public IReadOnlyDictionary<string, ArgbColor>? PreviewColors => PreviewEntry is { } entry ? _themes.GetEditorColors(entry) : null;

	// The selected theme, before the picker has shown it; the "missing" line shows what is on screen.
	private ThemeCatalogEntry? PreviewEntry
		=> Picker.SelectedItem is { IsMissing: false } item && _themes.Catalog.Find(item.Id) is { } entry ? entry : _themes.Current;

	/// <summary>
	/// Stops following the picker.
	/// </summary>
	public void Dispose()
		=> Picker.PropertyChanged -= HandlePickerChanged;

	private void HandlePickerChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ThemePickerViewModel.HasChanges))
			OnPropertyChanged(nameof(HasChanges));

		if (e.PropertyName != nameof(ThemePickerViewModel.SelectedItem))
			return;

		OnPropertyChanged(nameof(PreviewTheme));
		OnPropertyChanged(nameof(PreviewColors));
		SelectionChanged?.Invoke(this, EventArgs.Empty);
	}
}
