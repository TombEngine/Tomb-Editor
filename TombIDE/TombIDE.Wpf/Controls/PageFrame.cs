using System.Windows;
using System.Windows.Controls;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// The frame of a page that sets something up (design R8, R9: New Project, Import Project, and the sub-pages of the Level Manager): the heading with its Back over a rule, the body in a centered
/// column of 872 px, the summary line over a rule, and the footer with its buttons. The content of the control is the body; the style <c>ShellPageFrame</c> in <c>ShellStyles.xaml</c> is its
/// template. The control only has the places; the page puts a view in each.
/// </summary>
public sealed class PageFrame : ContentControl
{
	/// <summary>Identifies the <see cref="Heading"/> dependency property.</summary>
	public static readonly DependencyProperty HeadingProperty = DependencyProperty.Register(nameof(Heading), typeof(object), typeof(PageFrame));

	/// <summary>Identifies the <see cref="Summary"/> dependency property.</summary>
	public static readonly DependencyProperty SummaryProperty = DependencyProperty.Register(nameof(Summary), typeof(object), typeof(PageFrame));

	/// <summary>Identifies the <see cref="IsSummaryVisible"/> dependency property.</summary>
	public static readonly DependencyProperty IsSummaryVisibleProperty = DependencyProperty.Register(nameof(IsSummaryVisible), typeof(bool), typeof(PageFrame), new PropertyMetadata(true));

	/// <summary>Identifies the <see cref="Footer"/> dependency property.</summary>
	public static readonly DependencyProperty FooterProperty = DependencyProperty.Register(nameof(Footer), typeof(object), typeof(PageFrame));

	/// <summary>Gets or sets the heading: the Back button, the title and the muted line of the step.</summary>
	public object? Heading
	{
		get => GetValue(HeadingProperty);
		set => SetValue(HeadingProperty, value);
	}

	/// <summary>Gets or sets the summary line over the footer: what the primary button will do, or the error that stopped it.</summary>
	public object? Summary
	{
		get => GetValue(SummaryProperty);
		set => SetValue(SummaryProperty, value);
	}

	/// <summary>Gets or sets a value indicating whether the summary row (its text and the rule over it) is shown; a page with nothing to say yet hides it.</summary>
	public bool IsSummaryVisible
	{
		get => (bool)GetValue(IsSummaryVisibleProperty);
		set => SetValue(IsSummaryVisibleProperty, value);
	}

	/// <summary>Gets or sets the footer: the buttons, or the progress bar and Cancel while the page works.</summary>
	public object? Footer
	{
		get => GetValue(FooterProperty);
		set => SetValue(FooterProperty, value);
	}
}
