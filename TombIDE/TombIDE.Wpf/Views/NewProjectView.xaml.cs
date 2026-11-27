using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The New Project page (plan step 5.2). The view model does the work; the code behind puts the keyboard focus in the name box when the page opens, so that the user can type at once (design
/// V03: only the Project name box has the focus).
/// </summary>
public partial class NewProjectView : UserControl
{
	/// <summary>
	/// Creates the view.
	/// </summary>
	public NewProjectView()
	{
		InitializeComponent();

		Loaded += OnLoaded;
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
		=> _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
		{
			if (NameBox.IsVisible)
				_ = Keyboard.Focus(NameBox);
		});
}
