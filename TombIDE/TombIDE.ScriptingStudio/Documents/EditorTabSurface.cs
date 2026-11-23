using Nickelony.CodeKit.Documents.Views.Docking.AvalonDock.Wpf;
using Nickelony.CodeKit.Editor.Wpf;
using System;
using System.Windows;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Gives the selected document tab the surface of the editor that it shows (the owner's choice D of the visual pass): the library maps no <c>tab.*</c> key of a theme, so the studio
/// writes the two selected colours of the tab from the background and the text of the editor theme that it applied.
/// </summary>
internal static class EditorTabSurface
{
	/// <summary>
	/// Writes the selected tab colours from the editor surface colours that the resources hold now.
	/// </summary>
	/// <param name="resources">The resources of the application.</param>
	/// <returns>A handle that puts back what the write replaced.</returns>
	public static IDisposable Apply(ResourceDictionary resources)
	{
		var lease = new ResourceLease(resources);

		if (resources[EditorResourceKeys.EditorSurfaceBackground] is { } background)
			lease.Set(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundSelected, background);

		if (resources[EditorResourceKeys.EditorSurfaceForeground] is { } foreground)
			lease.Set(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForegroundSelected, foreground);

		return lease;
	}
}
