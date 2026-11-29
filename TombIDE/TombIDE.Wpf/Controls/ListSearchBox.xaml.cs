using System.Windows;
using System.Windows.Controls;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// The search box of a list pane: the text, the hint that shows while it is empty, and the count that shows inside the box during a search ("1 of 4"). The lists of the Level Manager and the
/// Plugin Manager use it, each with the automation ids of its own.
/// </summary>
public partial class ListSearchBox : UserControl
{
	/// <summary>Identifies the <see cref="Text"/> dependency property.</summary>
	public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
		nameof(Text),
		typeof(string),
		typeof(ListSearchBox),
		new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

	/// <summary>Identifies the <see cref="Hint"/> dependency property.</summary>
	public static readonly DependencyProperty HintProperty = DependencyProperty.Register(nameof(Hint), typeof(string), typeof(ListSearchBox), new PropertyMetadata(string.Empty));

	/// <summary>Identifies the <see cref="CountText"/> dependency property.</summary>
	public static readonly DependencyProperty CountTextProperty = DependencyProperty.Register(nameof(CountText), typeof(string), typeof(ListSearchBox), new PropertyMetadata(string.Empty));

	/// <summary>Identifies the <see cref="SearchAutomationId"/> dependency property.</summary>
	public static readonly DependencyProperty SearchAutomationIdProperty = DependencyProperty.Register(nameof(SearchAutomationId), typeof(string), typeof(ListSearchBox), new PropertyMetadata(string.Empty));

	/// <summary>Identifies the <see cref="CountAutomationId"/> dependency property.</summary>
	public static readonly DependencyProperty CountAutomationIdProperty = DependencyProperty.Register(nameof(CountAutomationId), typeof(string), typeof(ListSearchBox), new PropertyMetadata(string.Empty));

	/// <summary>
	/// Creates the box.
	/// </summary>
	public ListSearchBox()
		=> InitializeComponent();

	/// <summary>Gets or sets the text of the search.</summary>
	public string Text
	{
		get => (string)GetValue(TextProperty);
		set => SetValue(TextProperty, value);
	}

	/// <summary>Gets or sets the hint that shows in muted text while the box is empty.</summary>
	public string Hint
	{
		get => (string)GetValue(HintProperty);
		set => SetValue(HintProperty, value);
	}

	/// <summary>Gets or sets the text inside the box at its right edge during a search ("1 of 4").</summary>
	public string CountText
	{
		get => (string)GetValue(CountTextProperty);
		set => SetValue(CountTextProperty, value);
	}

	/// <summary>Gets or sets the automation id of the text box.</summary>
	public string SearchAutomationId
	{
		get => (string)GetValue(SearchAutomationIdProperty);
		set => SetValue(SearchAutomationIdProperty, value);
	}

	/// <summary>Gets or sets the automation id of the count.</summary>
	public string CountAutomationId
	{
		get => (string)GetValue(CountAutomationIdProperty);
		set => SetValue(CountAutomationIdProperty, value);
	}
}
