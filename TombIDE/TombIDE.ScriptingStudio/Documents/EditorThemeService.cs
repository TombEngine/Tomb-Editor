using DarkUI.WPF;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Wpf.Themes;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Windows;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Theming;
using TombLib.Workbench.Settings;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Gives the editors their colour theme (plan T31): the theme that the user chose (<see cref="StudioSettings.EditorTheme"/>), or the bundled default that goes with the
/// DarkUI palette, written to the application resources and set on every view.
/// </summary>
/// <remarks>
/// The themes are the bundled ones and the VS Code theme files in the folder of the user (<see cref="ScriptThemeService"/>); a theme that is added or removed there, a change
/// of the setting and a palette change (Dark, Black, Light, Classic) all select again. A chosen theme that is gone falls back to the default of the palette.
/// </remarks>
internal sealed class EditorThemeService : IDisposable
{
	private readonly ScriptThemeService _themes;
	private readonly ISettings _settings;
	private readonly IUiDispatcher _dispatcher;
	private readonly ILogger _logger;

	private IDisposable? _colors;
	private ScriptTheme? _current;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="EditorThemeService"/> class.
	/// </summary>
	/// <param name="themes">The bundled themes and the themes of the user.</param>
	/// <param name="settings">The settings, which hold the chosen theme.</param>
	/// <param name="dispatcher">The UI dispatcher: the resources of the application are written on its thread only.</param>
	/// <param name="logger">The logger.</param>
	public EditorThemeService(ScriptThemeService themes, ISettings settings, IUiDispatcher dispatcher, ILogger<EditorThemeService> logger)
	{
		_themes = themes;
		_settings = settings;
		_dispatcher = dispatcher;
		_logger = logger;

		ThemeManager.ThemeChanged += HandlePaletteChanged;
		_settings.SettingChanged += HandleSettingChanged;
		_themes.CatalogChanged += HandleCatalogChanged;

		_themes.StartWatching();

		Select(Defaults.CurrentTheme);
	}

	/// <summary>
	/// Occurs when the theme changed, so the views take it again.
	/// </summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Gets the theme of the editors, or <see langword="null"/> when the catalog has none.
	/// </summary>
	public ScriptTheme? Current => _current;

	/// <summary>
	/// Gets the themes that the user can choose from.
	/// </summary>
	public ScriptThemeCatalog Catalog => _themes.Catalog;

	/// <summary>
	/// Gets the theme that the editors take when nothing was chosen, for the palette of the window.
	/// </summary>
	public ScriptTheme? DefaultTheme => _themes.Catalog.GetDefault(IsDark(Defaults.CurrentTheme));

	/// <summary>
	/// Gives a view the current theme.
	/// </summary>
	/// <param name="view">The view.</param>
	public void Apply(ScriptEditorView view)
		=> view.Theme = _current?.Theme;

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		ThemeManager.ThemeChanged -= HandlePaletteChanged;
		_settings.SettingChanged -= HandleSettingChanged;
		_themes.CatalogChanged -= HandleCatalogChanged;
		ReleaseColors();
	}

	private static bool IsDark(Theme palette)
		=> palette is Theme.Dark or Theme.Black;

	private void HandlePaletteChanged(Theme palette)
	{
		Select(palette);

		// The colours of the editors are in the application resources now; the content of the host reads them again after the palette swap that raised this.
		HostedThemeRoots.RequestRefresh();

		Changed?.Invoke(this, EventArgs.Empty);
	}

	private void HandleSettingChanged(object? sender, SettingChangedEventArgs e)
	{
		if (!string.Equals(e.Id, StudioSettings.EditorTheme.Id, StringComparison.Ordinal))
			return;

		Reselect();
	}

	// The watcher of the themes folder raises on a thread of its own.
	private void HandleCatalogChanged(object? sender, EventArgs e)
	{
		if (_dispatcher.CheckAccess())
			Reselect();
		else
			_dispatcher.Post(Reselect);
	}

	private void Reselect()
	{
		if (_isDisposed)
			return;

		Select(Defaults.CurrentTheme);

		HostedThemeRoots.RequestRefresh();

		Changed?.Invoke(this, EventArgs.Empty);
	}

	// The applier puts the previous values of the application resources back, and a resource that a brush of the UI thread owns can only be written there: a studio that is
	// disposed from another thread hands the restore to the UI thread.
	private void ReleaseColors()
	{
		IDisposable? colors = _colors;

		_colors = null;

		if (colors is null)
			return;

		if (_dispatcher.CheckAccess())
			colors.Dispose();
		else
			_dispatcher.Post(colors.Dispose);
	}

	private void Select(Theme palette)
	{
		bool isDark = IsDark(palette);

		ReleaseColors();

		string chosen = _settings.Get(StudioSettings.EditorTheme);
		ScriptTheme? named = chosen.Length > 0 ? _themes.Catalog.Find(chosen) : null;

		if (chosen.Length > 0 && named is null)
			_logger.LogWarning("The chosen colour theme {Theme} is not there, so the default of the palette is used.", chosen);

		_current = named ?? _themes.Catalog.GetDefault(isDark);

		if (_current is null)
		{
			_logger.LogWarning("The theme catalog has no default theme for the {Kind} palettes, so the editors keep their own colors.", isDark ? "dark" : "light");

			return;
		}

		// The colours of the editor itself (background, selection, margins) are the application's to write; the grammar colours are the view's.
		if (Application.Current is { } application)
		{
			IDisposable editorColors = EditorThemeColorApplier.Apply(application.Resources, _current.Theme.Colors);
			IDisposable popupColors = PalettePopupColors.Apply(application.Resources);
			IDisposable tabColors = EditorTabSurface.Apply(application.Resources);

			_colors = new CompositeLease(tabColors, popupColors, editorColors);
		}
	}
}

// Disposes its leases in the order given, so the colours that depend on others go first.
internal sealed class CompositeLease(params IDisposable[] leases) : IDisposable
{
	/// <inheritdoc/>
	public void Dispose()
	{
		foreach (IDisposable lease in leases)
			lease.Dispose();
	}
}
