using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Signatures;
using TombLib.Scripting.IrisScript.Syntaxes;
using WpfStatusBar = System.Windows.Controls.Primitives.StatusBar;

namespace TombIDE.ScriptingStudio.Tests.StatusBar;

/// <summary>
/// The slide and the fade of the argument hint (F71): the active argument stays in view, the slide stays between the start and the end of the text,
/// and text that is cut off at an edge fades out there.
/// </summary>
[TestClass]
public class ArgumentHintSlideTests
{
	private const double Tolerance = 0.5;
	private const string Label = "Cmd= Alpha, Bravo, Charlie, Delta, Echo, Foxtrot, Golf, Hotel";

	private static readonly double[] s_densities = [1.0, 1.25];

	[TestMethod]
	public void TheLongSignatureOfTheOwnersScript_KeepsTheActiveArgumentInView_AtEveryArgumentAndSize()
	{
		// DefaultWindowsFont has 14 arguments; the script gives 16 values, so the last two are past the end.
		WpfTestHost.Run(() =>
		{
			string values = string.Join(',', Enumerable.Range(0, 16));
			string text = "[Title]\nDefaultWindowsFont= " + values;
			var lines = new IrisScriptLineService();
			var provider = new IrisScriptSignatureHelpProvider(new IrisScriptCommandService(lines, new IrisScriptMnemonicCatalogService(), new IrisScriptSyntaxCatalogService()));
			int valuesStart = text.IndexOf(values, StringComparison.Ordinal);
			int[] starts = [.. Enumerable.Range(0, 16).Select(i => valuesStart + string.Join(',', Enumerable.Range(0, i)).Length + (i == 0 ? 0 : 1))];

			foreach (double density in s_densities)
			{
				foreach (double width in new[] { 200.0, 365.0, 480.0, 564.0 })
				{
					for (int value = 0; value < 16; value++)
					{
						int caret = starts[value] + 1;
						ArgumentHint? hint = ArgumentHint.From(provider.GetSignatureHelp(new SignatureHelpRequest(DocumentUri.Untitled("test"), text, caret)));

						Assert.IsNotNull(hint);
						Assert.AreEqual(14, hint.Parameters.Count);
						Assert.AreEqual(Math.Min(value, 13), hint.ActiveIndex, $"The value {value} is in argument {Math.Min(value, 13)}: IrisScript clamps by design, so the last argument (often an array) takes the values past the end.");

						AssertActiveIsInView(hint, width, density, $"value {value}, width {width}, density {density}");
					}
				}
			}
		});
	}

	[TestMethod]
	public void TheSlideNeverLeavesTheTextOfTheSignature_AndTheFirstArgumentDoesNotSlide()
	{
		WpfTestHost.Run(() =>
		{
			foreach (double density in s_densities)
			{
				ArgumentHint first = SyntheticHint(0);
				double textWidth = ArgumentHintBox.MeasureText(first.Label, density);

				foreach (double width in new[] { 1.0, 20.0, 60.0, 150.0, textWidth - 1.0, textWidth, textWidth + 1.0, 4000.0 })
				{
					Assert.AreEqual(0.0, ArgumentHintBox.ComputeSlideOffset(first, width, density), $"The first argument shows the start of the text (width {width}).");

					for (int active = 0; active <= 9; active++)
					{
						double offset = ArgumentHintBox.ComputeSlideOffset(SyntheticHint(active), width, density);

						Assert.IsTrue(offset >= 0.0, $"The slide is never negative (argument {active}, width {width}): {offset}.");
						Assert.IsTrue(offset <= Math.Max(0.0, textWidth - width) + 0.001, $"The slide never goes past the end of the text (argument {active}, width {width}): {offset}.");
					}
				}
			}
		});
	}

	[TestMethod]
	public void AMiddleArgument_SlidesJustFarEnoughForTheNextOneAndTheFade_AndTheLastOneShowsTheEnd()
	{
		WpfTestHost.Run(() =>
		{
			foreach (double density in s_densities)
			{
				const double width = 200.0;
				double textWidth = ArgumentHintBox.MeasureText(Label, density);
				ArgumentHint middle = SyntheticHint(3);
				(int start, _) = middle.Parameters[3];
				(int nextStart, int nextLength) = middle.Parameters[4];
				double expected = ArgumentHintBox.MeasureText(Label[..(nextStart + nextLength)], density) + ArgumentHintBox.FadeWidth - width;

				ArgumentHintView view = ArgumentHintBox.ComputeView(middle, width, density);

				Assert.IsTrue(ArgumentHintBox.MeasureText(Label[..start], density) - ArgumentHintBox.FadeWidth >= expected, "The next argument decides here, not the start of the current one.");
				Assert.AreEqual(expected, view.Offset, 0.01, $"The next argument ends where the fade begins (density {density}).");
				Assert.IsTrue(view.IsStartCut && view.IsEndCut, "Text is cut off on both sides.");

				ArgumentHintView last = ArgumentHintBox.ComputeView(SyntheticHint(8), width, density);

				Assert.AreEqual(textWidth - width, last.Offset, 0.01, "The last argument shows the end of the text.");
				Assert.IsTrue(last.IsStartCut);
				Assert.IsFalse(last.IsEndCut, "Nothing is cut off at the end of the text, so nothing fades there.");

				ArgumentHintView firstView = ArgumentHintBox.ComputeView(SyntheticHint(0), width, density);

				Assert.AreEqual(0.0, firstView.Offset);
				Assert.IsFalse(firstView.IsStartCut);
				Assert.IsTrue(firstView.IsEndCut);
			}
		});
	}

	[TestMethod]
	public void PastTheEnd_ARepeatingListKeepsItsLastArgumentInView_AndOtherSignaturesShowTheEndWithNothingHighlighted()
	{
		WpfTestHost.Run(() =>
		{
			foreach (double density in s_densities)
			{
				const string repeating = "Cmd= Name, Mode, Value...";
				const string fixedLength = "Cmd= Name, Mode, Value, Option, Another, Padding, More Padding";
				const double width = 120.0;
				ArgumentHint list = new(repeating, [(5, 4), (11, 4), (17, 8)], 5);
				ArgumentHint plain = new(fixedLength, [(5, 4), (11, 4), (17, 5)], 9);

				Assert.IsTrue(list.RepeatsLastArgument);
				Assert.IsFalse(plain.RepeatsLastArgument);
				Assert.AreEqual(2, list.GetHighlightedIndex(), "A value past the end of a repeating list belongs to its last argument.");
				Assert.IsNull(plain.GetHighlightedIndex(), "Past the end of a fixed signature, no argument is highlighted.");

				double plainWidth = ArgumentHintBox.MeasureText(fixedLength, density);
				ArgumentHintView plainView = ArgumentHintBox.ComputeView(plain, width, density);

				Assert.AreEqual(plainWidth - width, plainView.Offset, 0.01, "The end of the signature shows.");
				Assert.IsTrue(plainView.IsStartCut);
				Assert.IsFalse(plainView.IsEndCut);

				// In a box narrower than the list, the last argument is the end of it and starts in view.
				ArgumentHintView narrow = ArgumentHintBox.ComputeView(list, 100.0, density);
				double listWidth = ArgumentHintBox.MeasureText(repeating, density);

				Assert.AreEqual(listWidth - 100.0, narrow.Offset, 0.01, "The last argument is the end of the list.");
				Assert.IsTrue(ArgumentHintBox.MeasureText(repeating[..17], density) - narrow.Offset >= ArgumentHintBox.FadeWidth - Tolerance, "The last argument starts in view.");
			}
		});
	}

	[TestMethod]
	public void TheHintKeepsAnIndexPastTheArguments_WhichTheLibraryTurnsIntoTheFirstArgument()
	{
		const string label = "Cmd= A, B, C";
		ParameterInformation[] parameters = [new("A"), new("B"), new("C")];

		var past = new SignatureHelpInformation([new SignatureInformation(label, parameters: parameters)], activeParameter: SignatureActiveParameterSelection.At(parameters.Length + 1));

		Assert.AreEqual(0, past.ActiveParameterIndex, "The library applies the LSP default to an index past the arguments.");

		ArgumentHint? hint = ArgumentHint.From(past);

		Assert.IsNotNull(hint);
		Assert.AreEqual(parameters.Length + 1, hint.ActiveIndex, "The hint keeps the caret past the end.");
		Assert.IsTrue(hint.IsPastEnd);
		Assert.IsNull(hint.GetHighlightedIndex(), "A fixed signature highlights nothing past its end.");

		// The selection of the signature wins over the one of the payload, as in the library.
		var own = new SignatureHelpInformation([new SignatureInformation(label, activeParameter: SignatureActiveParameterSelection.At(7), parameters: parameters)], activeParameter: SignatureActiveParameterSelection.At(1));

		Assert.AreEqual(7, ArgumentHint.From(own)?.ActiveIndex);

		// Inside the arguments, with no selection and with none active, the library's answer stands.
		var inside = new SignatureHelpInformation([new SignatureInformation(label, parameters: parameters)], activeParameter: SignatureActiveParameterSelection.At(1));
		var unspecified = new SignatureHelpInformation([new SignatureInformation(label, parameters: parameters)]);
		var none = new SignatureHelpInformation([new SignatureInformation(label, activeParameter: SignatureActiveParameterSelection.None, parameters: parameters)], activeParameter: SignatureActiveParameterSelection.At(9));

		Assert.AreEqual(1, ArgumentHint.From(inside)?.ActiveIndex);
		Assert.AreEqual(0, ArgumentHint.From(unspecified)?.ActiveIndex);
		Assert.IsNull(ArgumentHint.From(none)?.ActiveIndex, "A signature that says no argument is active stays so.");
	}

	[TestMethod]
	public void InDisplayMode_TheWidthIsMeasuredAsTheDisplayDrawsIt_SoTheLastArgumentStaysInView()
	{
		// The Classic theme draws text in Display mode, where the glyphs snap to whole pixels: the label is 1610 wide at 100% and 1472 at 125%, against 1517 in Ideal mode.
		WpfTestHost.Run(() =>
		{
			foreach (double density in s_densities)
			{
				const double width = 347.0;
				ArgumentHint last = OwnersHint(13);
				double ideal = ArgumentHintBox.MeasureText(last.Label, density);
				double display = ArgumentHintBox.MeasureText(last.Label, density, formattingMode: TextFormattingMode.Display);

				Assert.IsTrue(Math.Abs(ideal - display) > 20.0, $"The two modes measure differently at {density}: {ideal} and {display}.");

				ArgumentHintView view = ArgumentHintBox.ComputeView(last, width, density, formattingMode: TextFormattingMode.Display);

				Assert.AreEqual(display - width, view.Offset, 0.01, $"The last argument ends at the right edge (density {density}).");
				Assert.AreEqual(display - width, ArgumentHintBox.ComputeSlideOffset(last, width, density, formattingMode: TextFormattingMode.Display), 0.01);
				Assert.IsTrue(view.IsStartCut);
				Assert.IsFalse(view.IsEndCut, "Nothing is cut off at the end of the text.");

				// A middle argument: the next one ends where the fade begins, by the width of the display.
				ArgumentHint middle = OwnersHint(4);
				(int nextStart, int nextLength) = middle.Parameters[5];
				double expected = ArgumentHintBox.MeasureText(middle.Label[..(nextStart + nextLength)], density, formattingMode: TextFormattingMode.Display) + ArgumentHintBox.FadeWidth - width;

				Assert.AreEqual(expected, ArgumentHintBox.ComputeView(middle, width, density, formattingMode: TextFormattingMode.Display).Offset, 0.01, $"The next argument is in view (density {density}).");
			}
		});
	}

	[TestMethod]
	public void TheBoxFollowsTheWayTheTextIsDrawn_AndTheMeasureIsTheWidthThatIsDrawn() => WpfTestHost.Run(() =>
	{
		const double width = 347.0;
		var box = new ArgumentHintBox { Width = width, Height = 20.0 };
		var ruler = new TextBlock { FontFamily = new FontFamily("Consolas"), TextWrapping = TextWrapping.NoWrap, HorizontalAlignment = HorizontalAlignment.Left };
		var window = new Window { Content = new StackPanel { Children = { box, ruler } }, Width = 500, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		TextOptions.SetTextFormattingMode(window, TextFormattingMode.Display);
		window.Show();

		try
		{
			ArgumentHint last = OwnersHint(13);

			box.SetHint(last);
			box.UpdateLayout();

			double density = VisualTreeHelper.GetDpi(box).PixelsPerDip;
			double fontSize = ((TextBlock)box.Child).FontSize;
			double display = ArgumentHintBox.MeasureText(last.Label, density, fontSize, TextFormattingMode.Display);

			Assert.AreEqual(display - width, box.SlideOffset, 0.01, "The box measures as the Classic theme draws.");
			Assert.IsFalse(box.FadesEnd, "The last argument ends at the edge, with no fade.");

			// The ruler is a text drawn the way the box draws it (the box itself slides by a margin, so its text has no width of its own to read).
			ruler.FontSize = fontSize;
			ruler.Text = last.Label;
			ruler.UpdateLayout();

			Assert.AreEqual(display, ruler.ActualWidth, 1.0, $"The measure is the width that is drawn.");

			// A change of the way text is drawn (a theme change) is followed.
			TextOptions.SetTextFormattingMode(window, TextFormattingMode.Ideal);
			box.UpdateLayout();

			Assert.AreEqual(ArgumentHintBox.MeasureText(last.Label, density, fontSize) - width, box.SlideOffset, 0.01);

			ruler.UpdateLayout();

			Assert.AreEqual(ArgumentHintBox.MeasureText(last.Label, density, fontSize), ruler.ActualWidth, 1.0);
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void ATextThatFitsTheBox_NeverSlidesOrFades_AtAnyArgument()
	{
		WpfTestHost.Run(() =>
		{
			foreach (double density in s_densities)
			{
				double textWidth = ArgumentHintBox.MeasureText(Label, density);

				for (int active = 0; active <= 9; active++)
				{
					ArgumentHintView view = ArgumentHintBox.ComputeView(SyntheticHint(active), textWidth + 1.0, density);

					Assert.AreEqual(0.0, view.Offset, $"Argument {active} fits.");
					Assert.IsFalse(view.IsStartCut || view.IsEndCut, $"Nothing is cut off at argument {active}.");
				}
			}
		});
	}

	[TestMethod]
	public void ABoxNarrowerThanOneArgument_ShowsTheStartOfTheArgument_AndFadesBothEdges()
	{
		WpfTestHost.Run(() =>
		{
			foreach (double density in s_densities)
			{
				const double width = 30.0;
				ArgumentHint hint = SyntheticHint(2);
				(int start, int length) = hint.Parameters[2];
				double activeStart = ArgumentHintBox.MeasureText(Label[..start], density);

				Assert.IsTrue(ArgumentHintBox.MeasureText(Label.Substring(start, length), density) > width, "The argument is wider than the box.");

				ArgumentHintView view = ArgumentHintBox.ComputeView(hint, width, density);

				Assert.AreEqual(activeStart - (width / 2.0 < ArgumentHintBox.FadeWidth ? width / 2.0 : ArgumentHintBox.FadeWidth), view.Offset, 0.01, "The argument starts right after the fade.");
				Assert.IsTrue(view.IsStartCut && view.IsEndCut);

				// A box narrower than the two fades gives each edge half of it.
				ArgumentHintView tiny = ArgumentHintBox.ComputeView(hint, 10.0, density);

				Assert.AreEqual(activeStart - 5.0, tiny.Offset, 0.01);
			}
		});
	}

	[TestMethod]
	public void TheBoxFadesOnlyTheSideWhereTextIsCutOff_AndFollowsTheSizeTheHintAndTheFont() => WpfTestHost.Run(() =>
	{
		var box = new ArgumentHintBox { Width = 180.0, Height = 20.0 };
		var window = new Window { Content = box, Width = 400, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		try
		{
			box.SetHint(SyntheticHint(0));
			box.UpdateLayout();

			Assert.AreEqual((false, true), Sides(box), "At the first argument the end is cut off.");
			Assert.AreEqual(0.0, box.SlideOffset);

			box.SetHint(SyntheticHint(3));
			box.UpdateLayout();

			Assert.AreEqual((true, true), Sides(box), "In the middle, both ends are cut off.");
			Assert.IsTrue(box.SlideOffset > 0.0);

			box.SetHint(SyntheticHint(8));
			box.UpdateLayout();

			Assert.AreEqual((true, false), Sides(box), "At the last argument the start is cut off and the end of the text shows.");

			// The mask is transparent at a cut edge and opaque inside, over the width of the fade.
			var mask = (LinearGradientBrush)box.OpacityMask;

			Assert.AreEqual(0, mask.GradientStops[0].Color.A);
			Assert.AreEqual(255, mask.GradientStops[^1].Color.A);
			Assert.AreEqual(ArgumentHintBox.FadeWidth / 180.0, mask.GradientStops[1].Offset, 0.0001);

			// A wider box: the size changes, the view follows.
			box.SetHint(SyntheticHint(3));
			box.Width = 4000.0;
			box.UpdateLayout();

			Assert.AreEqual(0.0, box.SlideOffset, "The text fits now.");
			Assert.AreEqual((false, false), Sides(box));
			Assert.IsNull(box.OpacityMask, "A box that cuts nothing has no mask.");

			box.Width = 180.0;
			box.UpdateLayout();

			Assert.AreEqual((true, true), Sides(box), "A narrower box cuts again.");

			// A larger font makes the text wider and changes the slide (the font of the text, whatever puts it there: an implicit style of a theme pins it, so the window font does not reach it).
			double before = box.SlideOffset;

			((TextBlock)box.Child).FontSize = 20.0;
			box.UpdateLayout();

			double expected = ArgumentHintBox.ComputeSlideOffset(SyntheticHint(3), box.ActualWidth, VisualTreeHelper.GetDpi(box).PixelsPerDip, 20.0);

			Assert.AreNotEqual(before, box.SlideOffset, "The slide follows the font size.");
			Assert.AreEqual(expected, box.SlideOffset, 0.01);

			// Nothing to show: no slide, no fade.
			box.SetHint(null);

			Assert.AreEqual(0.0, box.SlideOffset);
			Assert.AreEqual((false, false), Sides(box));
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void TheMaskFollowsTheAlphaOfTheText_NotAThemeColor() => WpfTestHost.Run(() =>
	{
		var box = new ArgumentHintBox { Width = 180.0, Height = 20.0 };
		var window = new Window { Content = box, Width = 400, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		try
		{
			box.SetHint(SyntheticHint(3));
			box.UpdateLayout();

			var mask = (LinearGradientBrush)box.OpacityMask;

			Assert.IsTrue(mask.GradientStops.All(static stop => stop.Color is { R: 0, G: 0, B: 0 }), "The mask carries alpha only.");
			Assert.IsTrue(mask.IsFrozen);
			Assert.IsNull(box.Background, "The box has no background of its own to fade.");
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void EveryArgumentOfALongSignature_ShowsItsTextInTheBox_AndTheCutEdgesFadeToNothing() => WpfTestHost.Run(() =>
	{
		// The pixels, not the numbers: a slide past the width of the box once left the box empty (the clip of the text moved with the slide).
		const double width = 347.0;
		string[] names = ["IdWindowsFont", "FLAGS (DWF_...)", "LineSpacing", "MainMenuOffsets", "NewGameTitle", "LoadGameTitle", "NewGameList", "LoadGameList", "OptionSettings", "OptionCmdList", "PauseScreen", "StatList", "InventoryItemName", "ExamineText"];
		string label = "[Title] DefaultWindowsFont= " + string.Join(", ", names);
		var parameters = new List<(int Start, int Length)>();
		int searchFrom = 0;

		foreach (string name in names)
		{
			int start = label.IndexOf(name, searchFrom, StringComparison.Ordinal);

			parameters.Add((start, name.Length));
			searchFrom = start + name.Length;
		}

		var box = new ArgumentHintBox { Width = width, Height = 20.0 };
		var bar = new WpfStatusBar { Background = new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20)), Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0xDC, 0xDC)), Items = { box } };
		var window = new Window { Content = bar, Width = 500, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		try
		{
			for (int active = 0; active <= names.Length; active++)
			{
				box.SetHint(new ArgumentHint(label, parameters, active));
				box.UpdateLayout();

				// The bar is drawn whole, because the mask of the box works on what the box draws over its parent; ink is what differs from the bar behind it.
				var bitmap = new RenderTargetBitmap(500, (int)bar.ActualHeight, 96.0, 96.0, PixelFormats.Pbgra32);

				bitmap.Render(bar);

				var pixels = new byte[500 * (int)bar.ActualHeight * 4];

				bitmap.CopyPixels(pixels, 500 * 4, 0);

				Point origin = box.TranslatePoint(new Point(0.0, 0.0), bar);
				int left = (int)Math.Round(origin.X);
				int top = (int)Math.Round(origin.Y);

				int Ink(int fromX, int toX)
				{
					int best = 0;

					for (int y = top; y < top + (int)box.ActualHeight; y++)
					{
						for (int x = left + fromX; x < left + toX; x++)
						{
							int offset = ((y * 500) + x) * 4;

							best = Math.Max(best, Math.Max(Math.Abs(pixels[offset] - 0x20), Math.Max(Math.Abs(pixels[offset + 1] - 0x20), Math.Abs(pixels[offset + 2] - 0x20))));
						}
					}

					return best;
				}

				string because = $"argument {active}, slide {box.SlideOffset:F0}";

				Assert.IsTrue(Ink(0, (int)(width / 2)) > 0, $"The left half of the box shows text ({because}).");
				Assert.IsTrue(Ink((int)(width / 2), (int)width) > 0, $"The right half of the box shows text ({because}).");

				if (box.FadesStart)
					Assert.IsTrue(Ink(0, 1) < 20, $"The text fades to (almost) nothing at the left edge ({because}).");

				if (box.FadesEnd)
					Assert.IsTrue(Ink((int)width - 1, (int)width) < 20, $"The text fades to (almost) nothing at the right edge ({because}).");
			}
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	private static (bool Start, bool End) Sides(ArgumentHintBox box)
	{
		(bool start, bool end) = (box.FadesStart, box.FadesEnd);

		if (box.OpacityMask is not LinearGradientBrush mask)
		{
			Assert.IsFalse(start || end, "A fade without a mask.");

			return (false, false);
		}

		Assert.AreEqual(start, mask.GradientStops[0].Color.A == 0, "The mask is transparent at the start exactly where the start fades.");
		Assert.AreEqual(end, mask.GradientStops[^1].Color.A == 0, "The mask is transparent at the end exactly where the end fades.");

		return (start, end);
	}

	// DefaultWindowsFont of TRNG: fourteen arguments, with the caret in one of them.
	private static ArgumentHint OwnersHint(int active)
	{
		string[] names = ["IdWindowsFont", "FLAGS (DWF_...)", "LineSpacing", "MainMenuOffsets", "NewGameTitle", "LoadGameTitle", "NewGameList", "LoadGameList", "OptionSettings", "OptionCmdList", "PauseScreen", "StatList", "InventoryItemName", "ExamineText"];
		string label = "[Title] DefaultWindowsFont= " + string.Join(", ", names);
		var parameters = new List<(int Start, int Length)>();
		int searchFrom = 0;

		foreach (string name in names)
		{
			int start = label.IndexOf(name, searchFrom, StringComparison.Ordinal);

			parameters.Add((start, name.Length));
			searchFrom = start + name.Length;
		}

		return new ArgumentHint(label, parameters, active);
	}

	// Eight arguments of different lengths, with the caret in one of them.
	private static ArgumentHint SyntheticHint(int active)
	{
		string[] names = ["Alpha", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot", "Golf", "Hotel"];
		var parameters = new List<(int Start, int Length)>();

		foreach (string name in names)
			parameters.Add((Label.IndexOf(name, StringComparison.Ordinal), name.Length));

		return new ArgumentHint(Label, parameters, active > 7 ? 7 : active);
	}

	private static void AssertActiveIsInView(ArgumentHint hint, double width, double density, string because)
	{
		ArgumentHintView view = ArgumentHintBox.ComputeView(hint, width, density);
		double textWidth = ArgumentHintBox.MeasureText(hint.Label, density);
		double maximum = Math.Max(0.0, textWidth - width);

		Assert.IsTrue(view.Offset >= 0.0 && view.Offset <= maximum + 0.001, $"The slide stays inside the text ({because}): {view.Offset} of {maximum}.");
		Assert.AreEqual(view.Offset > Tolerance, view.IsStartCut, $"The start fades where it is cut ({because}).");
		Assert.AreEqual(textWidth - view.Offset > width + Tolerance, view.IsEndCut, $"The end fades where it is cut ({because}).");

		int? highlighted = hint.GetHighlightedIndex();

		Assert.IsNotNull(highlighted);

		int active = highlighted.Value;

		if (active == 0)
		{
			Assert.AreEqual(0.0, view.Offset, $"No slide at the first argument ({because}).");

			return;
		}

		(int start, int length) = hint.Parameters[active];
		(int nextStart, int nextLength) = hint.Parameters[Math.Min(active + 1, hint.Parameters.Count - 1)];
		double activeStart = ArgumentHintBox.MeasureText(hint.Label[..start], density) - view.Offset;
		double activeEnd = ArgumentHintBox.MeasureText(hint.Label[..(start + length)], density) - view.Offset;
		double nextEnd = ArgumentHintBox.MeasureText(hint.Label[..(nextStart + nextLength)], density) - view.Offset;
		double left = view.IsStartCut ? ArgumentHintBox.FadeWidth : 0.0;
		double right = width - (view.IsEndCut ? Math.Min(ArgumentHintBox.FadeWidth, width / 2.0) : 0.0);

		Assert.IsTrue(activeStart >= Math.Min(left, width / 2.0) - Tolerance || width < 2.0 * ArgumentHintBox.FadeWidth, $"The argument starts in view ({because}): {activeStart}.");

		if (activeEnd - activeStart <= right - left)
			Assert.IsTrue(activeEnd <= right + Tolerance, $"The argument fits and ends in view ({because}): {activeEnd} of {right}.");

		// The next argument is in view too, unless that would push the start of the current one out.
		Assert.IsTrue(nextEnd <= right + Tolerance || activeStart <= left + Tolerance, $"The next argument ends in view when there is room ({because}): {nextEnd} of {right}.");
	}
}
