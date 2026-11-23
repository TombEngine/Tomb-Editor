using DarkUI.WPF;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Wpf.Themes;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Windows;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Theming;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Gives the editors the colour theme that goes with the DarkUI palette: the bundled default theme of the palette's kind, written to the
/// application resources and set on every view (plan T31).
/// </summary>
/// <remarks>
/// A first, small piece: the choice of a theme by the user, user themes and the options page are phase 8. A palette change (the user switches
/// between Dark, Black, Light and Classic) picks the default of its kind again.
/// </remarks>
internal sealed class EditorThemeService : IDisposable
{
	private readonly ScriptThemeCatalog _catalog;
	private readonly IUiDispatcher _dispatcher;
	private readonly ILogger _logger;

	private IDisposable? _colors;
	private ScriptTheme? _current;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="EditorThemeService"/> class.
	/// </summary>
	/// <param name="resources">Locates the bundled themes.</param>
	/// <param name="dispatcher">The UI dispatcher: the resources of the application are written on its thread only.</param>
	/// <param name="logger">The logger.</param>
	public EditorThemeService(IScriptResourceLocator resources, IUiDispatcher dispatcher, ILogger<EditorThemeService> logger)
	{
		_dispatcher = dispatcher;
		_logger = logger;
		_catalog = ScriptThemeCatalog.LoadBundled(resources, logger);

		ThemeManager.ThemeChanged += HandlePaletteChanged;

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
		ReleaseColors();
	}

	private void HandlePaletteChanged(Theme palette)
	{
		Select(palette);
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
		bool isDark = palette is Theme.Dark or Theme.Black;

		ReleaseColors();
		_current = _catalog.GetDefault(isDark);

		if (_current is null)
		{
			_logger.LogWarning("The theme catalog has no default theme for the {Kind} palettes, so the editors keep their own colors.", isDark ? "dark" : "light");

			return;
		}

		// The colours of the editor itself (background, selection, margins) are the application's to write; the grammar colours are the view's.
		if (Application.Current is { } application)
			_colors = EditorThemeColorApplier.Apply(application.Resources, _current.Theme.Colors);
	}
}
