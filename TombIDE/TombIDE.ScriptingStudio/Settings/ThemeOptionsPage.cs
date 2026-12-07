using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The page "Colour theme" of the Options window (plan T31, R9 slice I3b): the window theme on top (the shared theme picker: live preview, stored on Apply, shown again on
/// Cancel) and below it the code colours of the editors (the themes grouped by where they come from, "same as the window theme" first), with a live preview of the effective
/// colours in a short script of each language of the workspace.
/// </summary>
/// <remarks>
/// The page owns the window theme and <see cref="StudioSettings.EditorTheme"/>: it has changes when either differs, Apply writes both (the window theme first), Cancel puts both
/// back and the reset takes both to their defaults.
/// </remarks>
internal sealed class ThemeOptionsPage : IOptionsResettablePage, IDisposable
{
	private readonly AppThemeService _appThemes;
	private readonly ISettings _settings;
	private readonly ILocalizationService _localization;
	private readonly EditorPreviewFactory _previews;
	private readonly Func<ScriptEditorSettings> _editorSettings;

	private ThemePageViewModel? _model;
	private ThemePickerViewModel? _picker;

	/// <summary>
	/// Initializes a new instance of the <see cref="ThemeOptionsPage"/> class.
	/// </summary>
	/// <param name="appThemes">The themes of the application: the catalog and the window theme.</param>
	/// <param name="settings">The settings.</param>
	/// <param name="localization">The texts.</param>
	/// <param name="previews">Makes the preview editors.</param>
	/// <param name="editorSettings">Gives the settings of the editor as the window holds them, so the preview shows the font that is being chosen.</param>
	public ThemeOptionsPage(AppThemeService appThemes, ISettings settings, ILocalizationService localization, EditorPreviewFactory previews, Func<ScriptEditorSettings> editorSettings)
	{
		_appThemes = appThemes;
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

		// The window theme first: it is applied already (the picker previews it), and the store may refuse.
		if (await CommitWindowThemeAsync(model, cancellationToken).ConfigureAwait(true) is { } windowReason)
			return windowReason;

		if (!model.HasCodeColourChanges)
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

		ThemePageViewModel model = Model;

		model.WindowTheme.SelectDefault();

		if (await CommitWindowThemeAsync(model, cancellationToken).ConfigureAwait(true) is { } windowReason)
			return windowReason;

		Cancel();

		return null;
	}

	/// <inheritdoc/>
	public void Cancel()
	{
		_picker?.Revert();
		_model?.Rebase(_settings.Get(StudioSettings.EditorTheme));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_appThemes.CatalogChanged -= HandleThemesChanged;

		_model?.Dispose();
		_picker?.Dispose();
	}

	// The store of the window theme refuses with an exception (a file that cannot be written); the page says why and keeps the choice on screen.
	private static async Task<string?> CommitWindowThemeAsync(ThemePageViewModel model, CancellationToken cancellationToken)
	{
		try
		{
			await model.WindowTheme.CommitAsync(cancellationToken).ConfigureAwait(true);

			return null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			return exception.Message;
		}
	}

	// A theme file that is dropped in the folder, or removed, while the window is open shows in the list at once (the service raises this on the UI thread).
	private void HandleThemesChanged(object? sender, EventArgs e)
		=> _model?.Reload();

	private ThemePageViewModel CreateModel()
	{
		// The picker keys the localization it is given to its own texts, so it gets an instance of its own.
		_picker = new ThemePickerViewModel(_appThemes, new LocalizationService());

		var model = new ThemePageViewModel(_appThemes, _picker, _settings.Get(StudioSettings.EditorTheme), _localization);

		_appThemes.CatalogChanged += HandleThemesChanged;

		return model;
	}
}
