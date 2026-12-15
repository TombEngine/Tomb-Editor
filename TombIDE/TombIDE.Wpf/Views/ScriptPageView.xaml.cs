using System.Windows;
using System.Windows.Controls;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Wpf.Studio;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The view of the Script mode: the surface that the Scripting Studio of the session is shown in. It offers the surface and its window to the session each time it is loaded, and takes the
/// studio out of it when it is unloaded, so the studio can be shown again by the next view of the mode (or of another window) without losing a document.
/// </summary>
public partial class ScriptPageView : UserControl
{
	private StudioHostTarget? _target;
	private ScriptPageViewModel? _page;

	/// <summary>
	/// Creates the view.
	/// </summary>
	public ScriptPageView()
	{
		InitializeComponent();

		Loaded += OnLoaded;
		Unloaded += OnUnloaded;
		DataContextChanged += OnDataContextChanged;
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
		=> Offer();

	private void OnUnloaded(object sender, RoutedEventArgs e)
		=> Release();

	// The shell shows the Script page of another project in the same view when the project in front changes, because both pages have the same template and WPF keeps the view and only changes its
	// data context: the studio of the project that went away leaves the surface, and the studio of the new project takes its place. Neither Loaded nor Unloaded is raised for that.
	private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
	{
		Release();

		if (IsLoaded)
			Offer();
	}

	// Offers the surface and its window to the session of the page.
	private void Offer()
	{
		// The window comes from the tree of this view: the view is in a window when it is loaded, and no global main window is read.
		if (DataContext is not ScriptPageViewModel page || Window.GetWindow(this) is not { } owner)
			return;

		Release();

		_page = page;
		_target = new StudioHostTarget(Surface, owner);

		page.AttachContainer(_target);
	}

	// The studio leaves the surface of this view; the session keeps the studio running.
	private void Release()
	{
		if (_page is not null && _target is not null)
			_page.DetachContainer(_target);

		_page = null;
		_target = null;
	}
}
