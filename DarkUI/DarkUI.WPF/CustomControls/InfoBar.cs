using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DarkUI.WPF.CustomControls;

/// <summary>How much an <see cref="InfoBar"/> matters: its glyph follows it.</summary>
public enum InfoBarSeverity
{
	/// <summary>Something the user may want to know; nothing is wrong.</summary>
	Information,

	/// <summary>Something that needs the user, or may cost something.</summary>
	Warning,

	/// <summary>Something that did not work.</summary>
	Error
}

/// <summary>
/// A notice inside a page: a 1 px highlight frame with 12 px padding, a glyph, an optional title, the message, actions, optional content under the message (rows of problems) and a footer.
/// The glyph and the actions are centred vertically on the block of the text (a text has at least the 24 px of one line, so a notice of one line is centred on its line), and a tall action centres the text too.
/// The close button stays at the top right, as it does in most notices. The actions sit at the right of the text, and move under it, right-aligned, when the text would
/// get less than <see cref="MinimumTextWidth"/> beside them. The control knows no application type: the application gives it text, a glyph and the content of the actions.
/// </summary>
[TemplatePart(Name = "PART_Close", Type = typeof(Button))]
public class InfoBar : ContentControl
{
	/// <summary>The least height of the band that holds the glyph, the text and the actions: the height of one line of the text with its 4 px above and below.</summary>
	public const double BandHeight = 24;

	/// <summary>Identifies the <see cref="Severity"/> dependency property.</summary>
	public static readonly DependencyProperty SeverityProperty = DependencyProperty.Register(
		nameof(Severity), typeof(InfoBarSeverity), typeof(InfoBar), new PropertyMetadata(InfoBarSeverity.Information, OnTextChanged));

	/// <summary>Identifies the <see cref="Title"/> dependency property.</summary>
	public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
		nameof(Title), typeof(string), typeof(InfoBar), new PropertyMetadata(string.Empty, OnTextChanged));

	/// <summary>Identifies the <see cref="Message"/> dependency property.</summary>
	public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
		nameof(Message), typeof(string), typeof(InfoBar), new PropertyMetadata(string.Empty, OnTextChanged));

	/// <summary>Identifies the <see cref="Icon"/> dependency property.</summary>
	public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
		nameof(Icon), typeof(ImageSource), typeof(InfoBar), new PropertyMetadata(null));

	/// <summary>Identifies the <see cref="Actions"/> dependency property.</summary>
	public static readonly DependencyProperty ActionsProperty = DependencyProperty.Register(
		nameof(Actions), typeof(object), typeof(InfoBar), new PropertyMetadata(null));

	/// <summary>Identifies the <see cref="ActionsTemplate"/> dependency property.</summary>
	public static readonly DependencyProperty ActionsTemplateProperty = DependencyProperty.Register(
		nameof(ActionsTemplate), typeof(DataTemplate), typeof(InfoBar), new PropertyMetadata(null));

	/// <summary>Identifies the <see cref="Footer"/> dependency property.</summary>
	public static readonly DependencyProperty FooterProperty = DependencyProperty.Register(
		nameof(Footer), typeof(object), typeof(InfoBar), new PropertyMetadata(null));

	/// <summary>Identifies the <see cref="FooterTemplate"/> dependency property.</summary>
	public static readonly DependencyProperty FooterTemplateProperty = DependencyProperty.Register(
		nameof(FooterTemplate), typeof(DataTemplate), typeof(InfoBar), new PropertyMetadata(null));

	/// <summary>Identifies the <see cref="IsClosable"/> dependency property.</summary>
	public static readonly DependencyProperty IsClosableProperty = DependencyProperty.Register(
		nameof(IsClosable), typeof(bool), typeof(InfoBar), new PropertyMetadata(false));

	/// <summary>Identifies the <see cref="CloseCommand"/> dependency property.</summary>
	public static readonly DependencyProperty CloseCommandProperty = DependencyProperty.Register(
		nameof(CloseCommand), typeof(ICommand), typeof(InfoBar), new PropertyMetadata(null));

	/// <summary>Identifies the <see cref="CloseButtonName"/> dependency property.</summary>
	public static readonly DependencyProperty CloseButtonNameProperty = DependencyProperty.Register(
		nameof(CloseButtonName), typeof(string), typeof(InfoBar), new PropertyMetadata("Close"));

	/// <summary>Identifies the <see cref="MinimumTextWidth"/> dependency property.</summary>
	public static readonly DependencyProperty MinimumTextWidthProperty = DependencyProperty.Register(
		nameof(MinimumTextWidth), typeof(double), typeof(InfoBar), new PropertyMetadata(320.0));

	/// <summary>Identifies the <see cref="HasTitle"/> dependency property.</summary>
	public static readonly DependencyProperty HasTitleProperty = DependencyProperty.Register(
		nameof(HasTitle), typeof(bool), typeof(InfoBar), new PropertyMetadata(false));

	// The name that the notice had when its automation peer last told of it, so that a change is raised once.
	private string _lastName = string.Empty;

	/// <summary>Gets or sets how much the notice matters. It chooses the glyph that the control draws when it has no <see cref="Icon"/>.</summary>
	public InfoBarSeverity Severity
	{
		get => (InfoBarSeverity)GetValue(SeverityProperty);
		set => SetValue(SeverityProperty, value);
	}

	/// <summary>Gets or sets the first line, in semibold; empty for a notice without one.</summary>
	public string Title
	{
		get => (string)GetValue(TitleProperty);
		set => SetValue(TitleProperty, value);
	}

	/// <summary>Gets or sets the text of the notice.</summary>
	public string Message
	{
		get => (string)GetValue(MessageProperty);
		set => SetValue(MessageProperty, value);
	}

	/// <summary>Gets or sets the glyph of the notice, 16 px; the control draws its own glyph of the severity when it is <see langword="null"/>.</summary>
	public ImageSource? Icon
	{
		get => (ImageSource?)GetValue(IconProperty);
		set => SetValue(IconProperty, value);
	}

	/// <summary>Gets or sets what the actions are: the content of the actions, which <see cref="ActionsTemplate"/> shows.</summary>
	public object? Actions
	{
		get => GetValue(ActionsProperty);
		set => SetValue(ActionsProperty, value);
	}

	/// <summary>Gets or sets the template of <see cref="Actions"/>.</summary>
	public DataTemplate? ActionsTemplate
	{
		get => (DataTemplate?)GetValue(ActionsTemplateProperty);
		set => SetValue(ActionsTemplateProperty, value);
	}

	/// <summary>Gets or sets the content under the content of the control, over a hairline: the buttons that commit or cancel what the notice offers.</summary>
	public object? Footer
	{
		get => GetValue(FooterProperty);
		set => SetValue(FooterProperty, value);
	}

	/// <summary>Gets or sets the template of <see cref="Footer"/>.</summary>
	public DataTemplate? FooterTemplate
	{
		get => (DataTemplate?)GetValue(FooterTemplateProperty);
		set => SetValue(FooterTemplateProperty, value);
	}

	/// <summary>Gets or sets a value indicating whether the notice has a close button at its right edge.</summary>
	public bool IsClosable
	{
		get => (bool)GetValue(IsClosableProperty);
		set => SetValue(IsClosableProperty, value);
	}

	/// <summary>Gets or sets what the close button does.</summary>
	public ICommand? CloseCommand
	{
		get => (ICommand?)GetValue(CloseCommandProperty);
		set => SetValue(CloseCommandProperty, value);
	}

	/// <summary>Gets or sets the name of the close button for UI Automation (a screen reader says it). The control has the English default; an application that is localized gives its own text.</summary>
	public string CloseButtonName
	{
		get => (string)GetValue(CloseButtonNameProperty);
		set => SetValue(CloseButtonNameProperty, value);
	}

	/// <summary>Gets or sets the width that the text needs beside the actions; narrower, the actions move under the text.</summary>
	public double MinimumTextWidth
	{
		get => (double)GetValue(MinimumTextWidthProperty);
		set => SetValue(MinimumTextWidthProperty, value);
	}

	/// <summary>Gets a value indicating whether the notice has a title.</summary>
	public bool HasTitle
	{
		get => (bool)GetValue(HasTitleProperty);
		private set => SetValue(HasTitleProperty, value);
	}

	/// <inheritdoc/>
	protected override AutomationPeer OnCreateAutomationPeer()
		=> new InfoBarAutomationPeer(this);

	private static void OnTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
	{
		var bar = (InfoBar)sender;

		bar.HasTitle = bar.Title.Length > 0;

		// The name of the notice follows its text. A screen reader or another UI Automation client hears of it only while the notice is on screen: a notice that is being taken apart (its template
		// is replaced when the application shows another notice, or none) has no element left to name, and Windows refuses an event for it.
		if (!bar.IsLoaded || PresentationSource.FromVisual(bar) is null || !AutomationPeer.ListenerExists(AutomationEvents.PropertyChanged))
			return;

		if (UIElementAutomationPeer.FromElement(bar) is not InfoBarAutomationPeer peer)
			return;

		string name = peer.GetName();

		if (name == bar._lastName)
			return;

		string previous = bar._lastName;

		bar._lastName = name;

		try
		{
			peer.RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, previous, name);
		}
		catch (ArgumentException)
		{
			// The element went away between the check and the event; the name is read again from the control by whoever asks next.
		}
	}

	private sealed class InfoBarAutomationPeer(InfoBar owner) : FrameworkElementAutomationPeer(owner)
	{
		protected override string GetClassNameCore()
			=> nameof(InfoBar);

		protected override AutomationControlType GetAutomationControlTypeCore()
			=> AutomationControlType.Group;

		// The name is the text of the notice; the base name of a content control is the text of its content, which for a notice is the object that the application gave it.
		protected override string GetNameCore()
		{
			string name = AutomationProperties.GetName(owner);

			if (!string.IsNullOrEmpty(name))
				return name;

			return owner.Title.Length > 0 ? owner.Title + ". " + owner.Message : owner.Message;
		}
	}
}
