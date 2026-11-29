using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Import Level page (plan step 6.3). The view model does the work; the code behind puts the keyboard focus in the level name box once the page is shown, with the name selected (design V14).
/// </summary>
public partial class ImportLevelView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public ImportLevelView()
	{
		InitializeComponent();

		Loaded += OnLoaded;
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
		=> _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
		{
			if (Fields.NameTextBox is not { IsEnabled: true } box)
				return;

			_ = Keyboard.Focus(box);

			box.SelectAll();
		});
}
