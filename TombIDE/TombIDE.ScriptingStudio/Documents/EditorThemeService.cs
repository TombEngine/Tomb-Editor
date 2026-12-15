using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Theming;
using TombLib.Theming.Wpf;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Gives the editors their colors (plan T31, R9 slice I3a; F43): the code colors of the one theme of the application, set on every view as the code theme and written as
/// editor colors by the contributors that this service adds to the theme service of the application.
/// </summary>
/// <remarks>
/// The editor colors are part of the swap of the theme: <see cref="EditorColorsContributor"/> and <see cref="EditorTabSurface"/> write into the dictionary that the swap
/// brings, so a switch of the theme recolors the editors in the same step and nothing is written to the application resources afterwards. After each swap
/// <see cref="Changed"/> tells the views to take the code theme again. There is no editor-only theme: an <c>editor.theme</c> value that an older preview stored in the
/// settings file is kept there and never read.
/// </remarks>
internal sealed class EditorThemeService : IDisposable
{
	private readonly AppThemeService _themes;
	private readonly IUiDispatcher _dispatcher;
	private readonly EditorColorsContributor _colors = new();
	private IDisposable? _registration;

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="EditorThemeService"/> class and adds the contributors of the editor colors to the theme service, which applies the
	/// theme again once for the registration.
	/// </summary>
	/// <param name="themes">The theme service of the application: the theme and the contributors.</param>
	/// <param name="dispatcher">The UI dispatcher: the theme is applied on its thread only.</param>
	public EditorThemeService(AppThemeService themes, IUiDispatcher dispatcher)
	{
		_themes = themes;
		_dispatcher = dispatcher;

		ThemeManager.ThemeDefinitionChanged += HandleThemeApplied;

		// One registration, so the studio costs one swap of the theme when it starts and one when it stops; the tab surface reads the colors that are written before it.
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

		ReleaseContributors();
	}

	// Runs after the swap of every theme, whoever applied it.
	private void HandleThemeApplied(ThemeDefinition theme)
		=> Changed?.Invoke(this, EventArgs.Empty);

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

	// The editor colors (300) and the tab surface that reads them (310) as one registration.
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
