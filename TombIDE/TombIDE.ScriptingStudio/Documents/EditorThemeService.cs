using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Theming;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Gives the editors their colours (plan T31, R9 slice I3a): the code colours of the window theme, or the theme that the user chose instead
/// (<see cref="StudioSettings.EditorTheme"/>), set on every view as the code theme and written as editor colours by the contributors that this service adds to the theme
/// service of the application.
/// </summary>
/// <remarks>
/// The editor colours are part of the swap of the window theme: <see cref="EditorColorsContributor"/> and <see cref="EditorTabSurface"/> write into the dictionary that the
/// swap brings, so a switch of the window theme recolours the editors in the same step and nothing is written to the application resources afterwards. A change of the
/// setting, a change of the themes folder that the chosen theme depends on and a switch of the window theme all end in that one swap, after which <see cref="Changed"/>
/// tells the views to take the code theme again. A chosen theme that is gone falls back to the code colours of the window theme.
/// </remarks>
internal sealed class EditorThemeService : IDisposable
{
	private readonly AppThemeService _themes;
	private readonly ISettings _settings;
	private readonly IUiDispatcher _dispatcher;
	private readonly ILogger _logger;
	private readonly EditorColorsContributor _colors;
	private IDisposable? _registration;

	private string? _missingLogged;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="EditorThemeService"/> class and adds the contributors of the editor colours to the theme service, which applies the
	/// theme again once for the registration.
	/// </summary>
	/// <param name="themes">The theme service of the application: the window theme, the catalog and the contributors.</param>
	/// <param name="settings">The settings, which hold the code colours that the user chose.</param>
	/// <param name="dispatcher">The UI dispatcher: the theme is applied on its thread only.</param>
	/// <param name="logger">The logger.</param>
	public EditorThemeService(AppThemeService themes, ISettings settings, IUiDispatcher dispatcher, ILogger<EditorThemeService> logger)
	{
		_themes = themes;
		_settings = settings;
		_dispatcher = dispatcher;
		_logger = logger;
		_colors = new EditorColorsContributor(themes, GetOverride);

		ThemeManager.ThemeDefinitionChanged += HandleThemeApplied;
		_settings.SettingChanged += HandleSettingChanged;
		_themes.CatalogChanged += HandleCatalogChanged;

		// One registration, so the studio costs one swap of the theme when it starts and one when it stops; the tab surface reads the colours that are written before it.
		_registration = _themes.AddContributor(new StudioContributor(_colors, new EditorTabSurface()));
	}

	/// <summary>
	/// Occurs when the theme was applied, so the views take the code theme again.
	/// </summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Gets the code theme of the editors (the token rules and the semantic token styles), or <see langword="null"/> when the theme that is applied has none.
	/// </summary>
	public ColorTheme? CodeTheme
		=> _colors.CodeTheme ?? _themes.GetCodeTheme(_themes.Current);

	/// <summary>
	/// Gets the themes that the user can choose the code colours from: the bundled ones and the ones of the user (the built-in themes of the window carry the same code
	/// colours as two of the bundled ones, so they are not listed twice).
	/// </summary>
	public IReadOnlyList<ThemeCatalogEntry> ChoosableThemes
		=> [.. _themes.Catalog.Entries.Where(static entry => entry.Source != ThemeSource.BuiltIn)];

	/// <summary>
	/// Gives a view the current code theme.
	/// </summary>
	/// <param name="view">The view.</param>
	public void Apply(ScriptEditorView view)
		=> view.Theme = CodeTheme;

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		ThemeManager.ThemeDefinitionChanged -= HandleThemeApplied;
		_settings.SettingChanged -= HandleSettingChanged;
		_themes.CatalogChanged -= HandleCatalogChanged;

		ReleaseContributors();
	}

	// The entry of the chosen code colours, or null for the code colours of the window theme. Called by the contributor at every apply.
	private ThemeCatalogEntry? GetOverride()
	{
		string chosen = _settings.Get(StudioSettings.EditorTheme);

		if (chosen.Length == 0)
			return null;

		if (_themes.Catalog.Find(chosen) is { } entry)
			return entry;

		if (!string.Equals(_missingLogged, chosen, StringComparison.OrdinalIgnoreCase))
		{
			_missingLogged = chosen;
			_logger.LogWarning("The chosen colour theme {Theme} is not there, so the editors use the code colours of the window theme.", chosen);
		}

		return null;
	}

	// Runs after the swap of every theme, whoever applied it.
	private void HandleThemeApplied(ThemeDefinition theme)
		=> Changed?.Invoke(this, EventArgs.Empty);

	private void HandleSettingChanged(object? sender, SettingChangedEventArgs e)
	{
		if (!string.Equals(e.Id, StudioSettings.EditorTheme.Id, StringComparison.Ordinal))
			return;

		ReapplyOnTheUiThread();
	}

	// The watcher of the themes folder raises on the context of StartWatching; the theme of the chosen file may have changed or returned.
	private void HandleCatalogChanged(object? sender, EventArgs e)
	{
		if (!string.IsNullOrEmpty(_settings.Get(StudioSettings.EditorTheme)))
			ReapplyOnTheUiThread();
	}

	private void ReapplyOnTheUiThread()
	{
		if (_dispatcher.CheckAccess())
			Reapply();
		else
			_dispatcher.Post(Reapply);
	}

	private void Reapply()
	{
		if (!_isDisposed)
			_themes.Reapply();
	}

	// Removing a contributor applies the theme again, which only the UI thread may do: a studio that is disposed from another thread hands the removal to the UI thread.
	private void ReleaseContributors()
	{
		void Release()
		{
			_registration?.Dispose();
			_registration = null;
		}

		if (_dispatcher.CheckAccess())
			Release();
		else
			_dispatcher.Post(Release);
	}

	// The editor colours (300) and the tab surface that reads them (310) as one registration.
	private sealed class StudioContributor(EditorColorsContributor colors, EditorTabSurface tabs) : IThemeContributor
	{
		public int Order => EditorColorsContributor.ContributorOrder;

		public void Contribute(ThemeContribution contribution)
		{
			colors.Contribute(contribution);
			tabs.Contribute(contribution);
		}
	}
}
