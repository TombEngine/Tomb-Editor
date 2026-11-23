using System;
using System.Windows;
using TombLib.Workbench.Wpf.Theming;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Makes the popups, the breadcrumb menu and the rendered Markdown follow the palette of the window again after the colour map of an editor theme wrote its colours (the map writes the
/// package default for every key that the theme file does not name, which would turn the hover light on a dark palette). The palette is the source of truth for the chrome of a popup.
/// </summary>
internal static class PalettePopupColors
{
	/// <summary>
	/// Writes the palette mapping of the popup keys into the resources, over what the editor theme wrote.
	/// </summary>
	/// <param name="resources">The resources of the application.</param>
	/// <returns>A handle that puts back what the write replaced.</returns>
	public static IDisposable Apply(ResourceDictionary resources)
	{
		var lease = new ResourceLease(resources);

		foreach ((object key, object value) in NickelonyThemeBridge.CreatePopupMapping())
			lease.Set(key, value);

		return lease;
	}
}
