using Nickelony.CodeKit.ColorThemes;
using Nickelony.CodeKit.Editor.Wpf.Themes;
using Nickelony.Toolkit.ColorSpaces;
using System;
using System.Collections.Generic;
using TombLib.Theming.Wpf;

namespace TombLib.Scripting.Wpf.Theming;

/// <summary>
/// Gives the script editors their colours as part of the window theme: it writes the editor colours of the theme that is being applied (or of a code colour
/// theme that the user chose instead) into the dictionary that the theme service swaps in, so the editors recolour in the same swap as the window and nothing
/// writes the application resources afterwards.
/// </summary>
/// <remarks>
/// <para>
/// The colours are own keys of the dictionary, so they outrank the package theme files that the bridges merge below them (see <see cref="ContributorOrder"/>). A
/// theme that leaves out the keys of the popups, the menus or the breadcrumb leaves them to the bridge: CodeKit writes them only when the file describes them.
/// </para>
/// <para>
/// The contributor also remembers the code theme (the token rules and the semantic token styles) of the last theme that it saw, which a view takes through
/// <see cref="CodeTheme"/>, because the colours of the text are a property of the view and not a resource.
/// </para>
/// </remarks>
public sealed class EditorColorsContributor : IThemeContributor
{
	/// <summary>
	/// The position of the contributor: after the bridges of the dialogs (100) and of the Workbench (200), so the colours of the editor win over the keys that they
	/// map.
	/// </summary>
	public const int ContributorOrder = 300;

	private readonly AppThemeService _themes;
	private readonly Func<ThemeCatalogEntry?> _getOverride;

	/// <summary>
	/// Initializes a new instance of the <see cref="EditorColorsContributor"/> class.
	/// </summary>
	/// <param name="themes">The theme service, which reads the code theme and the editor colours of a catalog entry.</param>
	/// <param name="getOverride">
	/// Gives the entry of the code colours that the user chose instead of those of the window theme, or <see langword="null"/> when the editors take the code
	/// colours of the window theme. It is called at every apply, on the UI thread.
	/// </param>
	public EditorColorsContributor(AppThemeService themes, Func<ThemeCatalogEntry?> getOverride)
	{
		ArgumentNullException.ThrowIfNull(themes);
		ArgumentNullException.ThrowIfNull(getOverride);

		_themes = themes;
		_getOverride = getOverride;
	}

	/// <inheritdoc/>
	public int Order => ContributorOrder;

	/// <summary>
	/// Gets the code theme of the last theme that this contributor saw, or <see langword="null"/> when none was applied yet or the theme has no code colours.
	/// </summary>
	public ColorTheme? CodeTheme { get; private set; }

	/// <inheritdoc/>
	public void Contribute(ThemeContribution contribution)
	{
		ArgumentNullException.ThrowIfNull(contribution);

		ThemeCatalogEntry? chosen = _getOverride();

		ColorTheme? theme = chosen is null ? contribution.CodeTheme : _themes.GetCodeTheme(chosen);
		IReadOnlyDictionary<string, ArgbColor>? colors = chosen is null ? contribution.EditorColors : _themes.GetEditorColors(chosen);

		CodeTheme = theme;

		// The handle puts back what the write replaced; the dictionary is detached and discarded by the next apply, so nobody restores it.
		if (colors is not null)
			_ = EditorThemeColorApplier.Apply(contribution.Resources, colors);
	}
}
