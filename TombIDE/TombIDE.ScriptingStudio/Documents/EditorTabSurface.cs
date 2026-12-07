using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.Toolkit.Docking.AvalonDock.Wpf;
using System;
using TombLib.Theming.Wpf;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Gives the selected document tab the surface of the editor that it shows (the owner's choice D of the visual pass): the library maps no <c>tab.*</c> key of a theme, so the studio
/// writes the two selected colours of the tab from the background and the text of the editor colours that the theme carries.
/// </summary>
internal sealed class EditorTabSurface : IThemeContributor
{
	/// <summary>
	/// The position of the contributor: right after the editor colours (300), whose surface keys it reads.
	/// </summary>
	public const int ContributorOrder = 310;

	/// <inheritdoc/>
	public int Order => ContributorOrder;

	/// <inheritdoc/>
	public void Contribute(ThemeContribution contribution)
	{
		ArgumentNullException.ThrowIfNull(contribution);

		// The editor colours are own keys of the dictionary by now; a theme without them leaves the key to the merged package files, which the indexer finds too.
		if (contribution.Resources[EditorResourceKeys.EditorSurfaceBackground] is { } background)
			contribution.Resources[EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundSelected] = background;

		if (contribution.Resources[EditorResourceKeys.EditorSurfaceForeground] is { } foreground)
			contribution.Resources[EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForegroundSelected] = foreground;
	}
}
