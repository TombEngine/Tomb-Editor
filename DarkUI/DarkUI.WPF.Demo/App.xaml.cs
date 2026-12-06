using System.Windows;

namespace DarkUI.WPF.Demo;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
	/// <summary>Switches between the Dark and the Light theme.</summary>
	public static void SwitchTheme()
		=> ThemeManager.Apply(ThemeManager.Current.IsDark ? Theme.Light : Theme.Dark);

	/// <inheritdoc/>
	protected override void OnStartup(StartupEventArgs e)
	{
		// The palette comes from ThemeManager, as in the editors; it goes in before the main window of StartupUri loads.
		ThemeManager.Apply(Theme.Dark);

		base.OnStartup(e);
	}
}
