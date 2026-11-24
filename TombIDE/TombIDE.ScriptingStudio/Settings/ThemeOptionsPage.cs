using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The page "Colour theme" of the Options window (plan T31, phase 8): the themes grouped by where they come from, with a live preview of the chosen one in a short script of
/// each language of the workspace, and the problems that the theme files of the user have.
/// </summary>
internal sealed class ThemeOptionsPage : IOptionsResettablePage, IDisposable
{
	private readonly EditorThemeService _themes;
	private readonly ISettings _settings;
	private readonly ILocalizationService _localization;
	private readonly EditorPreviewFactory _previews;
	private readonly Func<ScriptEditorSettings> _editorSettings;

	private ThemePageViewModel? _model;

	/// <summary>
	/// Initializes a new instance of the <see cref="ThemeOptionsPage"/> class.
	/// </summary>
	/// <param name="themes">The themes.</param>
	/// <param name="settings">The settings.</param>
	/// <param name="localization">The texts.</param>
	/// <param name="previews">Makes the preview editors.</param>
	/// <param name="editorSettings">Gives the settings of the editor as the window holds them, so the preview shows the font that is being chosen.</param>
	public ThemeOptionsPage(EditorThemeService themes, ISettings settings, ILocalizationService localization, EditorPreviewFactory previews, Func<ScriptEditorSettings> editorSettings)
	{
		_themes = themes;
		_settings = settings;
		_localization = localization;
		_previews = previews;
		_editorSettings = editorSettings;
	}

	/// <inheritdoc/>
	public string Id => "Theme";

	/// <inheritdoc/>
	public string Title => _localization["~TombIDE.Settings.Page.Theme"];

	/// <inheritdoc/>
	public IReadOnlyList<string> Keywords => [_localization["~TombIDE.Settings.Theme.Keywords"], StudioSettings.EditorTheme.Id];

	/// <inheritdoc/>
	public int Order => 15;

	/// <inheritdoc/>
	public IReadOnlyCollection<string> OwnedSettingIds => [StudioSettings.EditorTheme.Id];

	/// <inheritdoc/>
	public bool HasChanges => _model?.HasChanges == true;

	/// <summary>
	/// Gets the model of the page once it was shown.
	/// </summary>
	internal ThemePageViewModel Model => _model ??= CreateModel();

	/// <inheritdoc/>
	public FrameworkElement CreateContent(OptionsViewModel owner)
	{
		ThemePageViewModel model = Model;
		ScriptEditorSettings settings = _editorSettings();
		var views = new List<(string Title, ScriptEditorView View)>();

		foreach (TombLib.Scripting.Languages.IScriptLanguage language in _previews.Languages)
			views.Add((language.DisplayName, _previews.Create(language, settings, model.PreviewTheme)));

		return new ThemeOptionsView(model, views);
	}

	/// <inheritdoc/>
	public bool Search(string text)
		=> false;

	/// <inheritdoc/>
	public async Task<string?> ApplyAsync(CancellationToken cancellationToken)
	{
		if (_model is not { HasChanges: true } model)
			return null;

		SettingsWriteResult result = model.SelectedId.Length == 0
			? await _settings.ResetAsync(StudioSettings.EditorTheme, SettingScopes.User, cancellationToken).ConfigureAwait(true)
			: await _settings.SetAsync(StudioSettings.EditorTheme, model.SelectedId, SettingScopes.User, cancellationToken).ConfigureAwait(true);

		if (!result.Succeeded)
			return result.Reason ?? result.Outcome.ToString();

		model.Rebase(model.SelectedId);

		return null;
	}

	/// <inheritdoc/>
	public async Task<string?> ResetToDefaultsAsync(CancellationToken cancellationToken)
	{
		SettingsWriteResult result = await _settings.ResetAsync(StudioSettings.EditorTheme, SettingScopes.User, cancellationToken).ConfigureAwait(true);

		if (!result.Succeeded)
			return result.Reason ?? result.Outcome.ToString();

		Cancel();

		return null;
	}

	/// <inheritdoc/>
	public void Cancel()
		=> _model?.Rebase(_settings.Get(StudioSettings.EditorTheme));

	/// <inheritdoc/>
	public void Dispose()
		=> _themes.Changed -= HandleThemesChanged;

	// A theme file that is dropped in the folder, or removed, while the window is open shows in the list at once (the service raises this on the UI thread).
	private void HandleThemesChanged(object? sender, EventArgs e)
		=> _model?.Reload();

	private ThemePageViewModel CreateModel()
	{
		var model = new ThemePageViewModel(() => _themes.Catalog, _themes.DefaultTheme, _settings.Get(StudioSettings.EditorTheme), _localization);

		_themes.Changed += HandleThemesChanged;

		return model;
	}
}
