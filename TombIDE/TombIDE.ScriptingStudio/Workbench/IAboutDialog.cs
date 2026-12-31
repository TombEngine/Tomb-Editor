using System;
using System.Windows;
using System.Windows.Media.Imaging;
using TombLib.Updates;
using TombLib.WPF;
using TombLib.WPF.Features.About;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// Shows the About dialog of TombIDE.
/// </summary>
internal interface IAboutDialog
{
	/// <summary>
	/// Shows the dialog and waits until it is closed.
	/// </summary>
	void Show();
}

/// <summary>
/// The shared About window of the editors (<see cref="AboutWindow"/>) with the banner of TombIDE, owned by the host window like every dialog of the studio. The Help menu of the studio and the
/// title bar of the shell show this one window.
/// </summary>
public sealed class AboutDialog : IAboutDialog
{
	private const string BannerUri = "pack://application:,,,/TombIDE.ScriptingStudio;component/Resources/AboutScreen_800.png";

	/// <inheritdoc/>
	public void Show()
	{
		var window = new AboutWindow(new BitmapImage(new Uri(BannerUri)), SuiteApp.TombIDE);

		if (!DialogOwner.Attach(window))
			window.WindowStartupLocation = WindowStartupLocation.CenterScreen;

		_ = window.ShowDialog();
	}
}
