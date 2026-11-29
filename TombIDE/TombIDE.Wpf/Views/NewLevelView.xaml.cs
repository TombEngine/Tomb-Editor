using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The New Level page (plan step 6.3). The view model does the work; the code behind puts the keyboard focus in the level name box once the page is shown, with the name selected (design V13: only the
/// Level name box has the focus), so that typing replaces it.
/// </summary>
public partial class NewLevelView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public NewLevelView()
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
