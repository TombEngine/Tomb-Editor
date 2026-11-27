using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Import Project page (plan step 5.3). The view model does the work; the code behind puts the keyboard focus in the name box once the page is shown, with the name selected (design V05: only
/// the Project name box has the focus), so that typing replaces the name of the folder.
/// </summary>
public partial class ImportProjectView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public ImportProjectView()
	{
		InitializeComponent();

		Loaded += OnLoaded;
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
		=> _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
		{
			if (!NameBox.IsEnabled)
				return;

			_ = Keyboard.Focus(NameBox);

			NameBox.SelectAll();
		});
}
