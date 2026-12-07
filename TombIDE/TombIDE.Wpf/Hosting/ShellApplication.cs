using Microsoft.Extensions.DependencyInjection;
using System;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Wpf.Theming;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombIDE.Wpf.Hosting;

/// <summary>
/// The start of the WPF application of the new TombIDE, kept in one place so that the program and the test host start it the same way.
/// </summary>
public static class ShellApplication
{
	/// <summary>
	/// Makes the application, the theme of DarkUI, the dialogs and the message box, with the bridge of the Toolkit controls registered before the stored theme is applied: the controls
	/// of the Toolkit (the quick pick of the Command Center) read the keys that the bridge maps onto the DarkUI palette, and the startup is one swap of the palette.
	/// </summary>
	/// <param name="theming">Where the theme choice is stored and where the user themes are read.</param>
	/// <param name="registerDialogs">Registers the dialogs of the shell, or <see langword="null"/> for none.</param>
	/// <returns>The services that <see cref="WPFInitializer"/> registers.</returns>
	public static ServiceCollection Initialize(AppThemeOptions theming, Action<DialogCatalog>? registerDialogs)
		=> WPFInitializer.InitializeWPF(theming, registerDialogs, NickelonyThemeBridge.EnsureRegistered);
}
