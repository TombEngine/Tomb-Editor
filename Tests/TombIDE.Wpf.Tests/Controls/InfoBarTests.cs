using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TombIDE.Wpf.Tests.Infrastructure;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;

namespace TombIDE.Wpf.Tests.Controls;

/// <summary>
/// The InfoBar of DarkUI.WPF (plan step 8.2e, design U20): the frame, the glyph, the 24 px band that the glyph, the first line of the text and the actions share, the actions that move under
/// the text when it would get too little room, the content, the footer and the close button. The pictures land in <see cref="WpfTestHost.RenderFolder"/>.
/// </summary>
/// <remarks>
/// The DarkUI.WPF test project is on the branch of the DarkUI modernization and not on this one, so these tests are in the project of the views of the new TombIDE until that branch is merged.
/// </remarks>
[TestClass]
public class InfoBarTests
{
	private static InfoBar Create(string message = "One line of text.", string title = "", bool withAction = true)
	{
		// A control that is not in a window gets the style of the theme only when it is given it.
		var bar = new InfoBar { Message = message, Title = title, Style = (Style)Application.Current.FindResource(typeof(InfoBar)) };

		if (withAction)
		{
			bar.Actions = new Button
			{
				Content = "Update Engine...",
				Height = 24
			};
		}

		return bar;
	}

	private static Rect BoundsOf(FrameworkElement element, FrameworkElement ancestor)
		=> element.TransformToAncestor(ancestor).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));

	private static T Part<T>(InfoBar bar, string name)
		where T : DependencyObject
		=> (T)(bar.Template.FindName(name, bar) ?? throw new AssertFailedException("The template has no part " + name + "."));

	private static double Center(Rect rect)
		=> rect.Top + (rect.Height / 2);

	[TestMethod]
	public void TheFrameIsOnePixelOfHighlightAndTheGlyphIsEightPixelsFromItOnEverySide()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar bar = Create();

			_ = WpfTestHost.Render(bar, 900, 80, "infobar-frame");

			Assert.AreEqual(new Thickness(1), bar.BorderThickness);
			Assert.AreEqual(new Thickness(8, 4, 8, 4), bar.Padding);
			Assert.AreEqual(Application.Current.FindResource("Brush_FocusHighlight"), bar.BorderBrush);
			Assert.AreEqual(1 + 4 + 24 + 4 + 1, bar.DesiredSize.Height, 0.5, "A notice of one line is its 24 px band inside the padding.");
		});
	}

	[TestMethod]
	public void TheGlyphIsTheSameDistanceFromTheFrameAboveBelowAndAtTheLeft()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar bar = Create(withAction: false);

			_ = WpfTestHost.Render(bar, 600, 60, "infobar-balance");

			Rect glyph = BoundsOf(Part<FrameworkElement>(bar, "Glyph"), bar);

			Assert.AreEqual(1 + 8, glyph.Left, 0.5, "8 px of padding inside the 1 px frame.");
			Assert.AreEqual(glyph.Left, glyph.Top, 0.5, "The same above the glyph (4 px of padding and 4 px of the band).");
			Assert.AreEqual(glyph.Left, bar.DesiredSize.Height - glyph.Bottom, 0.5, "And below it.");
		});
	}

	[TestMethod]
	public void TheContentAndTheFooterStartInTheColumnOfTheText()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar bar = Create(withAction: false);

			bar.Content = new TextBlock { Text = "A row of problems", Height = 20 };
			bar.Footer = new Button { Content = "Fix Both and Use", Height = 24 };

			_ = WpfTestHost.Render(bar, 600, 160, "infobar-text-column");

			double textLeft = BoundsOf(Part<TextBlock>(bar, "MessageText"), bar).Left;

			Assert.AreEqual(textLeft, BoundsOf(Part<FrameworkElement>(bar, "PART_Content"), bar).Left, 0.5, "The rows of problems are under the text, not under the glyph.");
			Assert.AreEqual(textLeft, BoundsOf(Part<FrameworkElement>(bar, "FooterBorder"), bar).Left, 0.5, "So is the footer with its hairline.");
			Assert.AreEqual(8, bar.DesiredSize.Height - 1 - BoundsOf(Part<FrameworkElement>(bar, "FooterBorder"), bar).Bottom, 0.5, "8 px stay under the footer.");
		});
	}

	[TestMethod]
	public void TheRingAndTheMarksOfTheGlyphsAreCenteredOnTheMiddleOfTheSquare()
	{
		WpfTestHost.Run(() =>
		{
			foreach (StatusSeverity severity in Enum.GetValues<StatusSeverity>().Where(static severity => severity != StatusSeverity.None))
			{
				InfoBar bar = Create(severity + " notice", withAction: false);

				bar.Severity = severity;

				_ = WpfTestHost.Render(bar, 500, 60, "infobar-grid-" + severity.ToString().ToLowerInvariant());

				var ring = Part<System.Windows.Shapes.Ellipse>(bar, "GlyphRing");
				Rect mark = Part<System.Windows.Shapes.Path>(bar, "GlyphMark").Data.Bounds;

				// A ring of 14 px with a stroke of 1 px covers the whole pixels 1 to 14, so its middle is the middle of the 16 px square.
				Assert.AreEqual(1, Canvas.GetLeft(ring), severity + ": the ring starts on pixel 1.");
				Assert.AreEqual(1, Canvas.GetTop(ring), severity + ": the ring starts on pixel 1.");
				Assert.AreEqual(14, ring.Width, severity + ": the ring is 14 px wide.");
				Assert.AreEqual(14, ring.Height, severity + ": the ring is 14 px high.");
				Assert.AreEqual(8, mark.X + (mark.Width / 2), 0.001, severity + ": the mark is centred across.");
				Assert.AreEqual(8, mark.Y + (mark.Height / 2), 0.001, severity + ": the mark is centred down.");
			}
		});
	}
	[TestMethod]
	public void TheGlyphTheFirstLineAndTheActionShareOneBandSoAOneLineNoticeIsCenteredOnItsGlyph()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar bar = Create();

			_ = WpfTestHost.Render(bar, 900, 80, "infobar-one-line");

			FrameworkElement glyph = Part<FrameworkElement>(bar, "Glyph");
			var message = Part<TextBlock>(bar, "MessageText");
			var action = (Button)bar.Actions!;

			Rect glyphBounds = BoundsOf(glyph, bar);
			Rect messageBounds = BoundsOf(message, bar);
			Rect actionBounds = BoundsOf(action, bar);

			Assert.AreEqual(16, glyphBounds.Width, 0.5);
			Assert.AreEqual(Center(glyphBounds), Center(new Rect(messageBounds.X, messageBounds.Y, 1, 16)) + 0, 1.0, "The glyph is centred on the first line.");
			Assert.AreEqual(Center(glyphBounds), Center(actionBounds), 1.0, "So is the action.");
			Assert.AreEqual(8, messageBounds.Left - glyphBounds.Right, 1.0, "The text is 8 px from the glyph.");
			Assert.IsTrue(actionBounds.Left - messageBounds.Left > 0 && actionBounds.Right <= bar.ActualWidth - 8, "The action is at the right edge of the band.");
		});
	}

	[TestMethod]
	public void ALongTextCentersItsGlyphAndItsActionOnTheBlockOfTheText()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar bar = Create(string.Join(" ", Enumerable.Repeat("This is a longer text that wraps onto several lines of the notice.", 12)), "A title");

			_ = WpfTestHost.Render(bar, 900, 200, "infobar-long");

			FrameworkElement glyph = Part<FrameworkElement>(bar, "Glyph");
			var title = Part<TextBlock>(bar, "TitleText");
			var message = Part<TextBlock>(bar, "MessageText");
			var action = (Button)bar.Actions!;
			Rect block = Rect.Union(BoundsOf(title, bar), BoundsOf(message, bar));

			Assert.AreEqual(Visibility.Visible, title.Visibility);
			Assert.IsTrue(message.ActualHeight > 32, "The message wraps.");
			Assert.AreEqual(Center(block), Center(BoundsOf(glyph, bar)), 1.0, "The glyph is centred on the block of the text, not on its first line.");
			Assert.AreEqual(Center(block), Center(BoundsOf(action, bar)), 1.0, "So is the action.");
			Assert.IsTrue(BoundsOf(action, bar).Bottom < BoundsOf(message, bar).Bottom, "It does not go under the text.");
		});
	}

	[TestMethod]
	public void TwoOrThreeLinesAreCenteredAndOneLineStaysOnItsLine()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar one = Create("One line.");
			InfoBar three = Create(string.Join(" ", Enumerable.Repeat("A text that takes more than one line of the notice when it is narrow.", 6)));

			_ = WpfTestHost.Render(one, 900, 80, "infobar-centre-one");
			_ = WpfTestHost.Render(three, 700, 160, "infobar-centre-three");

			var oneMessage = Part<TextBlock>(one, "MessageText");
			var threeMessage = Part<TextBlock>(three, "MessageText");

			Assert.AreEqual(Center(BoundsOf(oneMessage, one)), Center(BoundsOf(Part<FrameworkElement>(one, "Glyph"), one)), 1.0, "One line: the glyph is on the line.");
			Assert.AreEqual(Center(BoundsOf(oneMessage, one)), Center(BoundsOf((Button)one.Actions!, one)), 1.0, "One line: the action is on the line.");
			Assert.IsTrue(threeMessage.ActualHeight >= 48, "Three lines: " + threeMessage.ActualHeight);
			Assert.AreEqual(Center(BoundsOf(threeMessage, three)), Center(BoundsOf(Part<FrameworkElement>(three, "Glyph"), three)), 1.0, "Three lines side by side: the glyph is in the middle.");
			Assert.AreEqual(Center(BoundsOf(threeMessage, three)), Center(BoundsOf((Button)three.Actions!, three)), 1.0, "Three lines side by side: so is the action.");
		});
	}

	[TestMethod]
	public void WhenTheActionsAreUnderTheTextTheGlyphIsCenteredOnTheTextAndTheActionsStayBelow()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar bar = Create(string.Join(" ", Enumerable.Repeat("A text that takes several lines of the notice when it is narrow.", 4)));

			_ = WpfTestHost.Render(bar, 360, 240, "infobar-centre-stacked");

			var message = Part<TextBlock>(bar, "MessageText");
			var action = (Button)bar.Actions!;

			Assert.IsTrue(BoundsOf(action, bar).Top >= BoundsOf(message, bar).Bottom - 1, "The actions are under the text.");
			Assert.AreEqual(Center(BoundsOf(message, bar)), Center(BoundsOf(Part<FrameworkElement>(bar, "Glyph"), bar)), 1.0, "The glyph is centred on the text, not on the text and the actions.");
			Assert.AreEqual(bar.ActualWidth - 8 - 1, BoundsOf(action, bar).Right, 1.0, "They are right-aligned.");
		});
	}

	[TestMethod]
	public void ATallActionCentersTheTextAndTheGlyphOnItself()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar bar = Create("One line.");

			((Button)bar.Actions!).Height = 60;

			_ = WpfTestHost.Render(bar, 900, 120, "infobar-centre-tall-action");

			var message = Part<TextBlock>(bar, "MessageText");
			Rect action = BoundsOf((Button)bar.Actions!, bar);

			Assert.AreEqual(Center(action), Center(BoundsOf(message, bar)), 1.0, "The text is centred on the tall action.");
			Assert.AreEqual(Center(action), Center(BoundsOf(Part<FrameworkElement>(bar, "Glyph"), bar)), 1.0, "So is the glyph.");
		});
	}

	[TestMethod]
	public void TheActionsMoveUnderTheTextWhenItWouldGetLessThanItsMinimumWidthBesideThem()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar wide = Create("A short text.");
			InfoBar narrow = Create("A short text.");

			_ = WpfTestHost.Render(wide, 700, 120, "infobar-actions-inline");
			_ = WpfTestHost.Render(narrow, 360, 120, "infobar-actions-under");

			var wideAction = (Button)wide.Actions!;
			var narrowAction = (Button)narrow.Actions!;
			var narrowMessage = Part<TextBlock>(narrow, "MessageText");

			Assert.IsTrue(BoundsOf(wideAction, wide).Top < 24, "At 700 px the action is in the band.");
			Assert.IsTrue(BoundsOf(narrowAction, narrow).Top >= BoundsOf(narrowMessage, narrow).Bottom - 1, "At 360 px it is under the text.");
			Assert.AreEqual(narrow.ActualWidth - 8 - 1, BoundsOf(narrowAction, narrow).Right, 1.0, "It is right-aligned.");
		});
	}

	[TestMethod]
	public void AtThreeHundredPixelsTheActionsAreUnderTheTextAndNothingOverflows()
	{
		// The window of the application cannot be made narrower than about 1000 px, so the move of the actions under the text below 320 px of text is shown here, in the test host.
		WpfTestHost.Run(() =>
		{
			InfoBar bar = Create("It was saved by TombIDE 1.x. The original file is kept as a backup in the project folder.", "This project was converted to the new project format");

			bar.Actions = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Children = { new Button { Content = "Show Backup in Explorer", Height = 24, Margin = new Thickness(0, 0, 8, 0) }, new Button { Content = "Dismiss", Height = 24 } }
			};

			_ = WpfTestHost.Render(bar, 300, 220, "infobar-300");

			var message = Part<TextBlock>(bar, "MessageText");
			Rect actions = BoundsOf((FrameworkElement)bar.Actions, bar);

			Assert.IsTrue(actions.Top >= BoundsOf(message, bar).Bottom - 1, "The actions are under the text.");
			Assert.IsTrue(actions.Right <= bar.ActualWidth - 8, "They stay inside the notice.");
			Assert.IsTrue(BoundsOf(message, bar).Right <= bar.ActualWidth - 8, "So does the text, which has the whole width.");
			Assert.IsTrue(message.ActualWidth > 200, "The text takes the width that the actions gave up: " + message.ActualWidth);
		});
	}

	[TestMethod]
	public void TheMinimumTextWidthIsTheCaseOfTheMove()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar bar = Create("A short text.");

			bar.MinimumTextWidth = 100;

			_ = WpfTestHost.Render(bar, 360, 120, "infobar-minimum-width");

			Assert.IsTrue(BoundsOf((Button)bar.Actions!, bar).Top < 24, "With 100 px as the minimum, 360 px have room for both.");
		});
	}

	[TestMethod]
	public void ASeverityHasItsOwnGlyphWhenTheApplicationGivesNoIcon()
	{
		WpfTestHost.Run(() =>
		{
			var glyphs = new Dictionary<StatusSeverity, string>();

			foreach (StatusSeverity severity in Enum.GetValues<StatusSeverity>().Where(static severity => severity != StatusSeverity.None))
			{
				InfoBar bar = Create(severity + " notice", withAction: false);

				bar.Severity = severity;

				_ = WpfTestHost.Render(bar, 500, 60, "infobar-" + severity.ToString().ToLowerInvariant());

				Assert.AreEqual(Visibility.Visible, Part<FrameworkElement>(bar, "Glyph").Visibility);
				Assert.AreEqual(Visibility.Collapsed, Part<Image>(bar, "PART_Icon").Visibility);

				glyphs[severity] = Part<System.Windows.Shapes.Path>(bar, "GlyphMark").Data.ToString();
			}

			Assert.AreEqual(4, glyphs.Values.Distinct().Count(), "The four severities are drawn differently (None is drawn as Information).");

			var withIcon = Create(withAction: false);

			withIcon.Icon = new DrawingImage(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 16, 16))));

			_ = WpfTestHost.Render(withIcon, 500, 60, "infobar-icon");

			Assert.AreEqual(Visibility.Visible, Part<Image>(withIcon, "PART_Icon").Visibility);
			Assert.AreEqual(Visibility.Collapsed, Part<FrameworkElement>(withIcon, "Glyph").Visibility);
		});
	}

	[TestMethod]
	public void TheContentAndTheFooterAreShownOnlyWhenTheyAreGiven()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar plain = Create(withAction: false);
			InfoBar full = Create(withAction: false);

			full.Content = new TextBlock { Text = "A row of problems", Height = 20 };
			full.Footer = new Button { Content = "Fix Both and Use", Height = 24 };

			_ = WpfTestHost.Render(plain, 600, 160, "infobar-plain");
			_ = WpfTestHost.Render(full, 600, 160, "infobar-content-footer");

			Assert.AreEqual(Visibility.Collapsed, Part<FrameworkElement>(plain, "PART_Content").Visibility);
			Assert.AreEqual(Visibility.Collapsed, Part<FrameworkElement>(plain, "FooterBorder").Visibility);
			Assert.AreEqual(Visibility.Visible, Part<FrameworkElement>(full, "FooterBorder").Visibility);
			Assert.IsTrue(full.DesiredSize.Height > plain.DesiredSize.Height + 20 + 2 + 12 + 12 + 24 + 4 - 1, "The content is 2 px under the band, the footer 12 px over its hairline with 12 px of padding, and 4 px more stay under the last row.");
		});
	}

	[TestMethod]
	public void TheNameOfTheCloseButtonIsEnglishUntilTheApplicationGivesItsOwn()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar bar = Create(withAction: false);

			bar.IsClosable = true;

			_ = WpfTestHost.Render(bar, 600, 60, "infobar-close-name");

			var close = Part<Button>(bar, "PART_Close");

			Assert.AreEqual("Close", AutomationProperties.GetName(close), "The control has an English default.");

			bar.CloseButtonName = "Fermer";

			_ = WpfTestHost.Render(bar, 600, 60, "infobar-close-name-local");

			Assert.AreEqual("Fermer", AutomationProperties.GetName(close), "A localized application names the button in its own language.");
		});
	}

	[TestMethod]
	public void TheCloseButtonIsThereOnlyForAClosableNoticeAndRunsItsCommand()
	{
		WpfTestHost.Run(() =>
		{
			int closed = 0;
			InfoBar bar = Create(withAction: false);

			bar.CloseCommand = new RelayCommandStub(() => closed++);

			_ = WpfTestHost.Render(bar, 600, 60, "infobar-not-closable");

			var close = Part<Button>(bar, "PART_Close");

			Assert.AreEqual(Visibility.Collapsed, close.Visibility);

			bar.IsClosable = true;

			_ = WpfTestHost.Render(bar, 600, 60, "infobar-closable");

			Assert.AreEqual(Visibility.Visible, close.Visibility);

			close.Command.Execute(null);

			Assert.AreEqual(1, closed);
		});
	}

	[TestMethod]
	public void TheNoticeIsAGroupForAScreenReaderNamedByItsTitleAndMessage()
	{
		WpfTestHost.Run(() =>
		{
			InfoBar bar = Create("The engine is out of date.", "Update available", withAction: false);

			_ = WpfTestHost.Render(bar, 600, 60, "infobar-automation");

			AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(bar);

			Assert.AreEqual(AutomationControlType.Group, peer.GetAutomationControlType());
			Assert.AreEqual("Update available. The engine is out of date.", peer.GetName());
			Assert.AreEqual(nameof(InfoBar), peer.GetClassName());
			Assert.IsFalse(bar.Focusable, "The notice is not a tab stop; its buttons are.");
		});
	}

	[TestMethod]
	public void ANoticeWithAnObjectAsContentIsNamedByItsTextNotByTheTextOfTheObject()
	{
		WpfTestHost.Run(() =>
		{
			// The application gives a notice its own object as content (the rows of its problems), and the name of a content control is the text of its content by default: a screen reader
			// read the name of the type (real exe, 8.2f).
			InfoBar bar = Create("The engine is out of date.", "Update available", withAction: false);

			bar.Content = new object();

			_ = WpfTestHost.Render(bar, 600, 90, "infobar-automation-content");

			AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(bar);

			Assert.AreEqual("Update available. The engine is out of date.", peer.GetName());
		});
	}

	private sealed class RelayCommandStub(Action action) : ICommand
	{
		public event EventHandler? CanExecuteChanged
		{
			add { }
			remove { }
		}

		public bool CanExecute(object? parameter)
			=> true;

		public void Execute(object? parameter)
			=> action();
	}
}
