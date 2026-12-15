using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// A row of problems (design U20): a 14 px icon on the first 16 px line, the subject in semibold ("Size:"), the text that wraps, and under the text the content of the row (the toolbar
/// buttons of its fixes), under a hairline with 8 px padding. The Problems tab of the Level Manager and the notices of the Game page use the same row, so that a problem looks the same
/// wherever it is told. The style <c>ProblemRowStyle</c> in <c>ShellStyles.xaml</c> is its template.
/// </summary>
public sealed class ProblemRow : ContentControl
{
	/// <summary>Identifies the <see cref="Icon"/> dependency property.</summary>
	public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(ImageSource), typeof(ProblemRow));

	/// <summary>Identifies the <see cref="Subject"/> dependency property.</summary>
	public static readonly DependencyProperty SubjectProperty = DependencyProperty.Register(nameof(Subject), typeof(string), typeof(ProblemRow), new PropertyMetadata(string.Empty));

	/// <summary>Identifies the <see cref="Text"/> dependency property.</summary>
	public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(ProblemRow), new PropertyMetadata(string.Empty));

	/// <summary>Gets or sets the icon of the row, 14 px.</summary>
	public ImageSource? Icon
	{
		get => (ImageSource?)GetValue(IconProperty);
		set => SetValue(IconProperty, value);
	}

	/// <summary>Gets or sets the subject of the problem, in semibold; empty for a row without one.</summary>
	public string Subject
	{
		get => (string)GetValue(SubjectProperty);
		set => SetValue(SubjectProperty, value);
	}

	/// <summary>Gets or sets what is wrong.</summary>
	public string Text
	{
		get => (string)GetValue(TextProperty);
		set => SetValue(TextProperty, value);
	}
}
