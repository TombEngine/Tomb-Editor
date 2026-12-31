using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The page "Theme" of the Options window: one theme for the whole window, the editors and the code. The themes are a list (the shared theme picker in its list
/// layout: live preview, stored on Apply, shown again on Cancel) with a preview of the code colors of the selected theme in a short script of each language of the workspace
/// beside it.
/// </summary>
/// <remarks>
/// The page owns no Studio setting: the theme is the one of the shell, which TombIDE's shell and the Studio share. Its changes, Apply, Cancel and reset are the picker's.
/// </remarks>
internal sealed class ThemeOptionsPage : IOptionsResettablePage, IDisposable
{
	private readonly AppThemeService _appThemes;
	private readonly ILocalizationService _localization;
	private readonly EditorPreviewFactory _previews;

	private ThemePageViewModel? _model;

	/// <summary>
	/// Initializes a new instance of the <see cref="ThemeOptionsPage"/> class.
	/// </summary>
	/// <param name="appThemes">The themes of the application: the catalog and the theme of the shell.</param>
	/// <param name="localization">The texts.</param>
	/// <param name="previews">Makes the preview editors.</param>
	public ThemeOptionsPage(AppThemeService appThemes, ILocalizationService localization, EditorPreviewFactory previews)
	{
		_appThemes = appThemes;
		_localization = localization;
		_previews = previews;
	}

	/// <inheritdoc/>
	public string Id => "Theme";

	/// <inheritdoc/>
	public string Title => _localization["~TombIDE.Settings.Page.Theme"];

	/// <inheritdoc/>
	public IReadOnlyList<string> Keywords => [_localization["~TombIDE.Settings.Theme.Keywords"]];

	/// <inheritdoc/>
	public int Order => 15;

	/// <inheritdoc/>
	public IReadOnlyCollection<string> OwnedSettingIds => [];

	/// <inheritdoc/>
	public bool HasChanges => _model?.HasChanges == true;

	/// <summary>
	/// Gets the model of the page once it was shown.
	/// </summary>
	internal ThemePageViewModel Model => _model ??= CreateModel();

	/// <inheritdoc/>
	public bool FillsPage => true;

	/// <inheritdoc/>
	public FrameworkElement CreateContent(OptionsViewModel owner)
	{
		ThemePageViewModel model = Model;

		return new ThemeOptionsView(model, new SettingsPreview(_previews, _previews.Languages, owner, model.PreviewTheme));
	}

	/// <inheritdoc/>
	public bool Search(string text)
		=> false;

	/// <inheritdoc/>
	public async Task<string?> ApplyAsync(CancellationToken cancellationToken)
	{
		if (_model is not { HasChanges: true } model)
			return null;

		return await CommitAsync(model, cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public async Task<string?> ResetToDefaultsAsync(CancellationToken cancellationToken)
	{
		ThemePageViewModel model = Model;

		model.Picker.SelectDefault();
		model.SelectDefaultTextRendering();

		return await CommitAsync(model, cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public void Cancel()
	{
		_model?.Picker.Revert();
		_model?.RevertTextRendering();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_model?.Dispose();
		_model?.Picker.Dispose();
	}

	// The store of the theme refuses with an exception (a file that cannot be written); the page says why and keeps the choice on screen.
	private static async Task<string?> CommitAsync(ThemePageViewModel model, CancellationToken cancellationToken)
	{
		try
		{
			// The theme is stored first, so when its store refuses the choice of the text rendering stays a draft. A refusal of the text rendering store after it leaves the theme stored.
			await model.Picker.CommitAsync(cancellationToken).ConfigureAwait(true);
			await model.CommitTextRenderingAsync(cancellationToken).ConfigureAwait(true);

			return null;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			return exception.Message;
		}
	}

	// The picker keys the localization it is given to its own texts, so it gets an instance of its own.
	private ThemePageViewModel CreateModel()
		=> new(_appThemes, new ThemePickerViewModel(_appThemes, new LocalizationService()), _localization);
}
