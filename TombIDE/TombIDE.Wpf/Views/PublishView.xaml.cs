using NLog;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using TombIDE.Presentation.Publish;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Wpf.Studio;

namespace TombIDE.Wpf.Views;

/// <summary>
/// The Publish page (plan step 6.7, design V18). The view model does the work; the view only puts the README editor in its place: the text editor that the Scripting Studio of the project makes (its
/// font, its size and its colors are the studio's), or, for a project without a studio, a plain text box. The text goes to and from <see cref="PublishPageViewModel.ReadmeText"/>.
/// </summary>
public partial class PublishView : UserControl
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private IStudioTextEditor? _editor;
	private PublishPageViewModel? _page;
	private int _generation;

	/// <summary>
	/// Creates the view.
	/// </summary>
	public PublishView()
	{
		InitializeComponent();

		Loaded += OnLoaded;
		Unloaded += OnUnloaded;
		DataContextChanged += OnDataContextChanged;
	}

	/// <summary>Gets a task that ends when the editor of the README is in its place (the editor of the studio, or the text box that stands in for it).</summary>
	public Task EditorReady { get; private set; } = Task.CompletedTask;

	private void OnLoaded(object sender, RoutedEventArgs e)
		=> EditorReady = AttachEditorAsync();

	private void OnUnloaded(object sender, RoutedEventArgs e)
		=> DetachEditor();

	private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
	{
		// The shell shows the page of another project in the same view: the editor of the old page goes, and the one of the new page is made.
		if (!IsLoaded)
			return;

		DetachEditor();

		EditorReady = AttachEditorAsync();
	}

	private async Task AttachEditorAsync()
	{
		if (DataContext is not PublishPageViewModel page || EditorHost.Child is not null)
			return;

		int generation = ++_generation;

		_page = page;

		IStudioTextEditor? editor = null;

		try
		{
			if (page.Session.Studio is ScriptingSessionStudio studio)
				editor = await studio.CreateTextEditorAsync();
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Warn(exception, "The Scripting Studio could not make the editor of the README; a text box is used.");
		}

		// The view went away or was given another page while the studio started.
		if (generation != _generation || !ReferenceEquals(page, DataContext) || EditorHost.Child is not null)
		{
			editor?.Dispose();

			return;
		}

		if (editor is null)
		{
			EditorHost.Child = CreateFallback(page);

			return;
		}

		_editor = editor;

		editor.Text = page.ReadmeText;
		editor.TextChanged += OnEditorTextChanged;
		page.PropertyChanged += OnPageChanged;

		EditorHost.Child = editor.View;
	}

	private static TextBox CreateFallback(PublishPageViewModel page)
	{
		var box = new TextBox
		{
			AcceptsReturn = true,
			// The DarkUI text box is one line tall: this one takes the height of its host and starts its text at the top.
			Height = double.NaN,
			VerticalContentAlignment = VerticalAlignment.Top,
			TextWrapping = TextWrapping.Wrap,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			BorderThickness = new Thickness(0),
			FontFamily = new FontFamily("Consolas")
		};

		box.SetBinding(TextBox.TextProperty, new Binding(nameof(PublishPageViewModel.ReadmeText)) { Source = page, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });

		return box;
	}

	private void OnEditorTextChanged(object? sender, EventArgs e)
	{
		if (_page is not null && _editor is not null)
			_page.ReadmeText = _editor.Text;
	}

	private void OnPageChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(PublishPageViewModel.ReadmeText) && _page is not null && _editor is not null)
			_editor.Text = _page.ReadmeText;
	}

	private void DetachEditor()
	{
		_generation++;

		if (_page is not null)
			_page.PropertyChanged -= OnPageChanged;

		if (_editor is not null)
		{
			_editor.TextChanged -= OnEditorTextChanged;
			_editor.Dispose();
			_editor = null;
		}

		EditorHost.Child = null;
		_page = null;
	}
}
