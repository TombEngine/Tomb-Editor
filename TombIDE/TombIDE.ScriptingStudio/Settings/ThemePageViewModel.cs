using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.Toolkit.ColorSpaces;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Theming.Wpf;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The model of the page "Theme" (F43): the shared theme picker, whose one theme colors the whole window, the editors and the code, and the code colors of the selected
/// line, which the previews beside the list show before the theme is applied. Beside the picker sits the choice "Text rendering" of the Classic theme (F82): aliased, smooth, or
/// smooth in the script editor only. It is enabled only while the theme on screen draws aliased text, shows at once like a theme does, and is stored with Apply.
/// </summary>
internal sealed partial class ThemePageViewModel : ObservableObject, IDisposable
{
	private readonly AppThemeService _themes;
	private bool _isFollowingStore;

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasChanges))]
	private TextRenderingOption _selectedTextRendering;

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

		TextRenderingOptions =
		[
			new(TextRenderingChoice.Aliased, Localization["~TombIDE.Settings.Theme.TextRendering_Aliased"]),
			new(TextRenderingChoice.Smooth, Localization["~TombIDE.Settings.Theme.TextRendering_Smooth"]),
			new(TextRenderingChoice.SmoothInScriptEditor, Localization["~TombIDE.Settings.Theme.TextRendering_SmoothInScriptEditor"])
		];

		_selectedTextRendering = FindOption(themes.TextRendering);

		picker.PropertyChanged += HandlePickerChanged;
		themes.CurrentChanged += HandleThemeChanged;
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
	public bool HasChanges => Picker.HasChanges || SelectedTextRendering.Choice != _themes.StoredTextRendering;

	/// <summary>
	/// Gets a value indicating whether the application offers the choice "Text rendering", so the page shows it.
	/// </summary>
	public bool HasTextRendering => _themes.HasTextRendering;

	/// <summary>
	/// Gets the label of the choice "Text rendering".
	/// </summary>
	public string TextRenderingLabel => Localization["~TombIDE.Settings.Theme.TextRendering"];

	/// <summary>
	/// Gets the values of the choice "Text rendering", in the order of the list.
	/// </summary>
	public IReadOnlyList<TextRenderingOption> TextRenderingOptions { get; }

	/// <summary>
	/// Gets a value indicating whether the choice has an effect: the theme on screen (the selected line, previewed) draws aliased text. The choice stays on the page, disabled, for a theme that draws smooth text.
	/// </summary>
	public bool IsTextRenderingEnabled => _themes.IsTextRenderingApplicable;

	/// <summary>
	/// Gets the sentence under the choice: what the values do, or, while the choice is disabled, that it applies to the Classic theme.
	/// </summary>
	public string TextRenderingDescription => IsTextRenderingEnabled ? TextRenderingValuesText : TextRenderingClassicOnlyText;

	/// <summary>
	/// Gets the sentence that says what the values do, which the page shows while the choice is enabled.
	/// </summary>
	public string TextRenderingValuesText => Localization["~TombIDE.Settings.Theme.TextRenderingDescription"];

	/// <summary>
	/// Gets the sentence that says the choice applies to the Classic theme, which the page shows while the choice is disabled.
	/// </summary>
	public string TextRenderingClassicOnlyText => Localization["~TombIDE.Settings.Theme.TextRenderingClassicOnly"];

	/// <summary>
	/// Stores the choice "Text rendering" when it was changed. The theme and its flag are the picker's.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the store.</param>
	/// <returns>A task that completes when the choice is stored.</returns>
	public async Task CommitTextRenderingAsync(CancellationToken cancellationToken = default)
	{
		if (SelectedTextRendering.Choice != _themes.StoredTextRendering)
			await _themes.StoreTextRenderingAsync(SelectedTextRendering.Choice, cancellationToken).ConfigureAwait(true);

		OnPropertyChanged(nameof(HasChanges));
	}

	/// <summary>
	/// Shows the stored choice again and selects its line. Nothing is stored.
	/// </summary>
	public void RevertTextRendering()
	{
		_themes.RevertTextRendering();

		FollowStore(_themes.StoredTextRendering);
	}

	/// <summary>
	/// Selects the default choice, <see cref="TextRenderingChoice.Aliased"/>, which is previewed like any other selection.
	/// </summary>
	public void SelectDefaultTextRendering()
		=> SelectedTextRendering = FindOption(TextRenderingChoice.Aliased);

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
	{
		Picker.PropertyChanged -= HandlePickerChanged;
		_themes.CurrentChanged -= HandleThemeChanged;
	}

	partial void OnSelectedTextRenderingChanged(TextRenderingOption value)
	{
		if (!_isFollowingStore)
			_themes.PreviewTextRendering(value.Choice);
	}

	private TextRenderingOption FindOption(TextRenderingChoice choice)
		=> TextRenderingOptions.First(option => option.Choice == choice);

	// The line goes back to a choice that is on screen already: no preview is made for it.
	private void FollowStore(TextRenderingChoice choice)
	{
		_isFollowingStore = true;

		try
		{
			SelectedTextRendering = FindOption(choice);
		}
		finally
		{
			_isFollowingStore = false;
		}
	}

	// A previewed theme may draw smooth text: the choice is then disabled and says what it applies to.
	private void HandleThemeChanged(object? sender, EventArgs e)
	{
		OnPropertyChanged(nameof(IsTextRenderingEnabled));
		OnPropertyChanged(nameof(TextRenderingDescription));
	}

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
