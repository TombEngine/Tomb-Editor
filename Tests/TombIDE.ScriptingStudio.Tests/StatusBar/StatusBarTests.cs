using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using TestSupport;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Signatures;
using TombLib.Scripting.IrisScript.Syntaxes;
using TombLib.Scripting.Wpf.Highlighting;
using TombLib.Theming.Wpf;
using TombLib.WPF;
using WpfStatusBar = System.Windows.Controls.Primitives.StatusBar;

namespace TombIDE.ScriptingStudio.Tests.StatusBar;

/// <summary>
/// The status bar in three zones (plan phase 5, T10): the registration API, the segments that follow the editor, and the argument hint box.
/// </summary>
[TestClass]
public class StatusBarTests
{
	[TestMethod]
	public void SegmentsAreOrderedWithinTheirZoneAndRemovedByTheirHandle() => WpfTestHost.Run(() =>
	{
		var service = new StatusBarService([]);

		IDisposable second = service.Register(new StatusBarSegment("b", StatusBarZone.Left, 20, new TextBlock()));
		_ = service.Register(new StatusBarSegment("a", StatusBarZone.Left, 10, new TextBlock()));
		_ = service.Register(new StatusBarSegment("c", StatusBarZone.Right, 1, new TextBlock()));

		CollectionAssert.AreEqual(new[] { "a", "b" }, service.Left.Select(static segment => segment.Id).ToArray());
		CollectionAssert.AreEqual(new[] { "c" }, service.Right.Select(static segment => segment.Id).ToArray());
		Assert.AreEqual(0, service.Center.Count);

		Assert.ThrowsException<InvalidOperationException>(() => service.Register(new StatusBarSegment("a", StatusBarZone.Right, 5, new TextBlock())));

		second.Dispose();
		second.Dispose();

		CollectionAssert.AreEqual(new[] { "a" }, service.Left.Select(static segment => segment.Id).ToArray());
	});

	[TestMethod]
	public void AContributorSuppliesItsSegments() => WpfTestHost.Run(() =>
	{
		var service = new StatusBarService([new OneSegment()]);

		Assert.AreEqual("mine", service.Center.Single().Id);
	});

	[TestMethod]
	public void TheStudioFillsTheThreeZones() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var bar = studio.Services.GetRequiredService<StatusBarService>();

		CollectionAssert.AreEqual(new[] { "position", "selection", "problems" }, bar.Left.Select(static segment => segment.Id).ToArray());
		CollectionAssert.AreEqual(new[] { "argumentHint" }, bar.Center.Select(static segment => segment.Id).ToArray());
		CollectionAssert.AreEqual(new[] { "build.state", "indentation", "encoding", "lineEnding", "language", "zoom" }, bar.Right.Select(static segment => segment.Id).ToArray());
	});

	[TestMethod]
	public void TheLanguageItem_NamesTheLanguageOfTheActiveEditor_AndCollapsesWithNoEditor() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var language = (TextBlock)studio.Services.GetRequiredService<StatusBarService>().Segments.Single(static segment => segment.Id == "language").Content;

		Assert.AreEqual(Visibility.Visible, language.Visibility, "The script of the project is open.");
		Assert.AreEqual(documents.ActiveView!.ScriptLanguage.DisplayName, language.Text);

		// A file that no language owns is plain text.
		File.WriteAllText(Path.Combine(studio.Root, "plain.md"), "text");
		_ = await documents.OpenAsync(Path.Combine(studio.Root, "plain.md"));

		Assert.AreEqual(documents.ActiveView.ScriptLanguage.DisplayName, language.Text);
		Assert.AreNotEqual(documents.Views.First().ScriptLanguage.DisplayName, language.Text, "The item names the language of the document that is active now.");

		_ = await documents.Closer.CloseAllAsync();

		Assert.AreEqual(Visibility.Collapsed, language.Visibility, "With no editor there is no language to name.");
	});

	[TestMethod]
	public void RowColumnAndSelectionFollowTheCaretOfTheActiveEditor() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var bar = studio.Services.GetRequiredService<StatusBarService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var position = (Button)bar.Left.Single(static segment => segment.Id == "position").Content;
		TextBlock selection = TextOf(bar, "selection");

		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		Assert.AreEqual("Ln 1, Col 1", position.Content);
		Assert.AreEqual(Visibility.Collapsed, selection.Visibility, "Nothing is selected.");

		documents.ActiveView!.Editor.CaretOffset = 5;

		Assert.AreEqual("Ln 1, Col 6", position.Content);

		documents.ActiveView.Editor.Select(0, 4);

		Assert.AreEqual("(4 selected)", selection.Text);
		Assert.AreEqual(Visibility.Visible, selection.Visibility);

		// Another tab is another editor: the segments follow it.
		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "Script.txt"));
		documents.ActiveView!.Editor.CaretOffset = documents.ActiveView.Editor.Document.GetLineByNumber(2).Offset + 2;

		Assert.AreEqual("Ln 2, Col 3", position.Content);
		Assert.AreEqual(Visibility.Collapsed, selection.Visibility);
	});

	[TestMethod]
	public void ZoomAndResetFollowTheEditor() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var bar = studio.Services.GetRequiredService<StatusBarService>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var zoom = (Button)bar.Right.Single(static segment => segment.Id == "zoom").Content;

		_ = await documents.OpenAsync(Path.Combine(studio.Root, "Notes.txt"));

		Assert.AreEqual(Visibility.Collapsed, zoom.Visibility, "The zoom shows only while it is not 100 %.");

		documents.ActiveView!.ZoomIn();

		Assert.AreEqual(Visibility.Visible, zoom.Visibility);
		Assert.AreNotEqual("Zoom: 100%", zoom.Content);

		zoom.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

		Assert.AreEqual(Visibility.Collapsed, zoom.Visibility, "A click on the zoom resets it.");
	});

	[TestMethod]
	public void TheCountsOfProblemsAreShown() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var bar = studio.Services.GetRequiredService<StatusBarService>();
		var problems = (StackPanel)bar.Segments.Single(static segment => segment.Id == "problems").Content;
		Button[] counts = [.. problems.Children.OfType<Button>()];

		Assert.AreEqual(2, counts.Length, "One button for the errors and one for the warnings.");
		Assert.AreEqual("0 errors", AutomationProperties.GetName(counts[0]));
		Assert.AreEqual("0 warnings", AutomationProperties.GetName(counts[1]));

		studio.Services.GetRequiredService<ProblemCounts>().Set(2, 5);

		Assert.AreEqual("2 errors", AutomationProperties.GetName(counts[0]));
		Assert.AreEqual("5 warnings", AutomationProperties.GetName(counts[1]));
	});

	[TestMethod]
	public void TheHintUnderlinesTheArgumentOfTheCaretAndNothingElse() => WpfTestHost.Run(() =>
	{
		var box = new ArgumentHintBox();
		ArgumentHint hint = HintOf(active: 1);

		box.SetHint(hint);

		Assert.AreEqual("Level= Name, Data, Mode", box.Text);
		Run underlined = box.FindUnderlined();

		Assert.AreEqual("Data", underlined.Text);

		// Nothing is highlighted on the command name, before the equals sign or past the last argument.
		box.SetHint(HintOf(active: null));

		Assert.IsNull(box.FindUnderlinedOrNull());
		Assert.AreEqual("Level= Name, Data, Mode", box.Text);

		box.SetHint(null);

		Assert.AreEqual(string.Empty, box.Text);
		Assert.IsNull(box.Hint);
	});

	[TestMethod]
	public void TheHintSlidesToKeepTheCurrentAndTheNextArgumentInView() => WpfTestHost.Run(() =>
	{
		// The rule: nothing slides while the whole text fits; otherwise the next argument ends in view (with the room of the fade), but the current one never starts out of view.
		Assert.AreEqual(0.0, ArgumentHintBox.ComputeSlide(activeStart: 100, nextEnd: 160, textWidth: 300, width: 400, fade: 16));
		Assert.AreEqual(116.0, ArgumentHintBox.ComputeSlide(activeStart: 300, nextEnd: 500, textWidth: 900, width: 400, fade: 16));
		Assert.AreEqual(284.0, ArgumentHintBox.ComputeSlide(activeStart: 300, nextEnd: 900, textWidth: 900, width: 100, fade: 16), "The start of the current argument never leaves the box.");
		Assert.AreEqual(500.0, ArgumentHintBox.ComputeSlide(activeStart: 800, nextEnd: 900, textWidth: 900, width: 400, fade: 16), "The slide stops where the text ends.");

		// In a real box: a narrow box slides for the last argument and slides back when the caret returns to the first.
		var box = new ArgumentHintBox { Width = 120.0, Height = 20.0 };
		var window = new Window { Content = box, Width = 200, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		try
		{
			box.SetHint(HintOf(active: 2));
			box.UpdateLayout();

			Assert.IsTrue(box.SlideOffset > 0.0, "The box is narrower than the signature.");

			box.SetHint(HintOf(active: 0));
			box.UpdateLayout();

			Assert.AreEqual(0.0, box.SlideOffset, "The text slides back to the start on the first argument.");
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void TheHintIsMadeFromTheSignatureOfTheLanguage() => WpfTestHost.Run(() =>
	{
		var signature = new SignatureInformation(
			"Level= Name, Data, Mode",
			activeParameter: SignatureActiveParameterSelection.At(1),
			parameters: [new ParameterInformation("Name"), new ParameterInformation("Data"), new ParameterInformation("Mode", labelRange: new Nickelony.CodeKit.Text.TextRange(19, 4))]);

		ArgumentHint hint = ArgumentHint.From(new SignatureHelpInformation([signature]))!;

		CollectionAssert.AreEqual(new[] { (7, 4), (13, 4), (19, 4) }, hint.Parameters.ToArray());
		Assert.AreEqual(1, hint.ActiveIndex);
		Assert.IsNull(ArgumentHint.From(null));
	});

	[TestMethod]
	public void TheHintUnderlinesTheFirstArgument_NotTheSameTextInTheNameOfTheCommand_F81() => WpfTestHost.Run(() =>
	{
		var lines = new IrisScriptLineService();
		var provider = new IrisScriptSignatureHelpProvider(new IrisScriptCommandService(lines, new IrisScriptMnemonicCatalogService(), new IrisScriptSyntaxCatalogService()));
		const string text = "[Level]\nAnimationSlot= 3, 0, 1";
		string[] markers = ["3,", "0,", " 1"];
		string[] expected = ["Slot", "AnimSlotFlags (ASF_...)", "AnimIndex"];

		for (int i = 0; i < markers.Length; i++)
		{
			int caret = text.IndexOf(markers[i], StringComparison.Ordinal) + 1;
			ArgumentHint? hint = ArgumentHint.From(provider.GetSignatureHelp(new SignatureHelpRequest(Nickelony.Toolkit.LocalPaths.DocumentUri.Untitled("test"), text, caret)));

			Assert.IsNotNull(hint);
			Assert.AreEqual(i, hint.ActiveIndex);
			Assert.IsTrue(hint.Label.StartsWith("[Level] AnimationSlot= Slot, AnimSlotFlags", StringComparison.Ordinal), hint.Label);

			var box = new ArgumentHintBox();

			box.SetHint(hint);

			(int start, string underlined) = box.FindUnderlinedSpan();

			Assert.AreEqual(expected[i], underlined, $"The argument {i} is underlined.");
			Assert.AreEqual(hint.Label.IndexOf(expected[i], hint.Label.IndexOf('=', StringComparison.Ordinal), StringComparison.Ordinal), start, "It is the argument past the equals sign, not the text in the name of the command.");
		}
	});

	[TestMethod]
	public void TheHintDoesNotUnderlineTheCommentAfterTheLastArgument() => WpfTestHost.Run(() =>
	{
		var lines = new IrisScriptLineService();
		var provider = new IrisScriptSignatureHelpProvider(new IrisScriptCommandService(lines, new IrisScriptMnemonicCatalogService(), new IrisScriptSyntaxCatalogService()));
		const string text = "[PCExtensions]\nCut= ";
		ArgumentHint? hint = ArgumentHint.From(provider.GetSignatureHelp(new SignatureHelpRequest(Nickelony.Toolkit.LocalPaths.DocumentUri.Untitled("test"), text, text.Length)));

		Assert.IsNotNull(hint);
		StringAssert.Contains(hint.Label, "; Default value");

		var box = new ArgumentHintBox();

		box.SetHint(hint);

		Assert.AreEqual(".TR4", box.FindUnderlinedSpan().Text, "The comment is shown but is not underlined.");
	});

	[TestMethod]
	public void TheHintOfALongGlobalTriggerSignature_KeepsTheCurrentAndTheNextArgumentInView_At100And150Percent() => WpfTestHost.Run(() =>
	{
		var lines = new IrisScriptLineService();
		var provider = new IrisScriptSignatureHelpProvider(new IrisScriptCommandService(lines, new IrisScriptMnemonicCatalogService(), new IrisScriptSyntaxCatalogService()));
		const string text = "[Level]\nGlobalTrigger= 1, IGNORE, GT_SCREEN_TIMER_REACHED, 240, 1, 2, 3";
		int[] carets = [.. new[] { "1,", "IGNORE", "GT_SCREEN", "240", ", 1,", ", 2,", "3" }.Select(marker => text.IndexOf(marker, StringComparison.Ordinal) + 1)];
		const double width = 420.0;

		foreach (double density in new[] { 1.0, 1.5 })
		{
			for (int i = 0; i < carets.Length; i++)
			{
				ArgumentHint hint = ArgumentHint.From(provider.GetSignatureHelp(new SignatureHelpRequest(Nickelony.Toolkit.LocalPaths.DocumentUri.Untitled("test"), text, carets[i])))!;

				Assert.IsNotNull(hint, "The signature of GlobalTrigger is long: " + hint?.Label);
				Assert.AreEqual(7, hint.Parameters.Count, "GlobalTrigger has seven arguments.");

				double slide = ArgumentHintBox.ComputeSlideOffset(hint, width, density);
				int active = hint.ActiveIndex!.Value;
				(int start, _) = hint.Parameters[active];
				(int nextStart, int nextLength) = hint.Parameters[Math.Min(active + 1, hint.Parameters.Count - 1)];
				double activeStart = ArgumentHintBox.MeasureText(hint.Label[..start], density);
				double nextEnd = ArgumentHintBox.MeasureText(hint.Label[..(nextStart + nextLength)], density);

				if (active == 0)
				{
					Assert.AreEqual(0.0, slide, "The text starts at the first argument.");

					continue;
				}

				Assert.IsTrue(activeStart - slide >= -0.5, $"The start of argument {active} stays in view at {density}: start {activeStart}, slide {slide}.");
				Assert.IsTrue(nextEnd - slide <= width + 0.5 || activeStart - slide <= 0.5, $"The next argument of {active} ends in view at {density}, unless the current one would leave: end {nextEnd}, slide {slide}.");
			}
		}
	});

	[TestMethod]
	public void TheHintBox_IsPlainSoftenedTextOfTheBar_AndStaysInTheBarWhileEmpty() => WpfTestHost.Run(() =>
	{
		var box = new ArgumentHintBox();
		var text = (TextBlock)box.Child;
		var bar = new WpfStatusBar { Background = new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20)), Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0xDC, 0xDC)), Items = { box } };
		var window = new Window { Content = bar, Width = 300, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		try
		{
			box.SetHint(HintOf(active: 1));

			// The text of the bar, three tenths of the way to its background: softer than the text, never a palette color of another surface.
			Assert.AreEqual(Color.FromRgb(0xA4, 0xA4, 0xA4), ((SolidColorBrush)text.Foreground).Color, "The hint is the text of the bar, softened.");
			Assert.IsNull(box.Background, "The hint has no box.");
			Assert.AreEqual(FontWeights.Normal, text.FontWeight);
			Assert.AreEqual("Consolas", text.FontFamily.Source);
			Assert.AreEqual(TextWrapping.NoWrap, text.TextWrapping);
			Assert.AreEqual(HorizontalAlignment.Left, text.HorizontalAlignment);

			// With nothing to show the box is empty, not hidden, so the bar does not jump.
			box.SetHint(null);

			Assert.AreEqual(string.Empty, box.Text);
			Assert.AreEqual(Visibility.Visible, box.Visibility);
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	[TestMethod]
	public void TheHintBox_ColorsTheSyntaxWithTheTokenTheme_AndClampsEachColorAgainstTheBarThatIsDrawn() => WpfTestHost.Run(() =>
	{
		// A theme color made for another background (dark blue, pale yellow) is moved until it reads on the bar that is drawn, whatever the bar is; a color that already reads stays.
		Color[] original = [Color.FromRgb(0x1E, 0x1E, 0x78), Color.FromRgb(0xF0, 0xF0, 0xA0), Color.FromRgb(0xFF, 0x80, 0x00)];

		IReadOnlyList<ScriptTextColor> Colorize(string text)
			=> [new ScriptTextColor(0, 6, original[0]), new ScriptTextColor(7, 4, original[1]), new ScriptTextColor(13, 4, original[2])];

		(string Name, Color Background, Color Foreground)[] bars =
		[
			("Dark editor", Color.FromRgb(0x20, 0x20, 0x20), Color.FromRgb(0xDC, 0xDC, 0xDC)),
			("Light editor", Colors.White, Color.FromRgb(0x3B, 0x3B, 0x3B)),
			("Black editor", Colors.Black, Color.FromRgb(0xDC, 0xDC, 0xDC)),
			("Dark Modern editor", Color.FromRgb(0x1F, 0x1F, 0x1F), Color.FromRgb(0xCC, 0xCC, 0xCC)),
			("Blue bar", Color.FromRgb(0x00, 0x7A, 0xCC), Colors.White)
		];

		foreach ((string name, Color barBackground, Color barForeground) in bars)
		{
			var box = new ArgumentHintBox();
			var bar = new WpfStatusBar { Background = new SolidColorBrush(barBackground), Foreground = new SolidColorBrush(barForeground), Items = { box } };
			var window = new Window { Content = bar, Width = 400, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			window.Show();

			try
			{
				box.SetHint(HintOf(active: 1), Colorize);

				var runs = ((TextBlock)box.Child).Inlines.OfType<Run>().ToList();
				string[] parts = ["Level=", "Name", "Data"];

				Assert.AreEqual("Level= Name, Data, Mode", box.Text, "Coloring never changes the text.");

				for (int i = 0; i < parts.Length; i++)
				{
					Run run = runs.Single(run => run.Text == parts[i]);
					Color shown = ((SolidColorBrush)run.Foreground).Color;

					Assert.AreEqual(ArgumentHintBox.EnsureContrast(original[i], barBackground), shown, $"{name}: '{parts[i]}' is clamped against the bar that is drawn.");

					ContrastReport.Record("StatusBar", $"argument hint '{parts[i]}'", name, "code color on the bar", TombLib.WPF.Theming.ColorContrast.GetRatio(shown, barBackground), ContrastReport.BodyText);
				}

				Assert.AreEqual("Data", box.FindUnderlined().Text, "The argument under the caret is still the underlined one.");
			}
			finally
			{
				window.Content = null;
				window.Close();
			}
		}
	});

	[TestMethod]
	public void TheStudioBar_IsTheFooterOfTheEditor_OnEveryTheme_AndTheHintReadsOnIt() => WpfTestHost.RunAsync(async () =>
	{
		// The bar takes the background and the text color of the editor (decision 95); the hint is worked out against that bar, so a theme change moves bar and hint together.
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var themes = studio.Services.GetRequiredService<AppThemeService>();
		StatusBarView? view = studio.View.FindVisualDescendant<StatusBarView>();

		Assert.IsNotNull(view, "The workbench shows the status bar.");

		var hint = (ArgumentHintBox)studio.Services.GetRequiredService<StatusBarService>().Center.Single().Content;
		var resources = Application.Current.Resources;

		try
		{
			foreach (string id in new[] { "darkui.dark", "darkui.light", "darkui.black", "darkui.classic", "tombide.vs15", "vscode.dark-modern", "vscode.light-modern" })
			{
				await studio.ShowThemeAsync(id);

				Color background = ((SolidColorBrush)resources[EditorResourceKeys.EditorSurfaceBackground]).Color;
				Color foreground = ((SolidColorBrush)resources[EditorResourceKeys.EditorSurfaceForeground]).Color;

				Assert.AreEqual(background, ((SolidColorBrush)view.Bar.Background).Color, $"{id}: the bar is the background of the editor.");
				Assert.AreEqual(foreground, ((SolidColorBrush)view.Bar.Foreground).Color, $"{id}: the bar has the text color of the editor.");

				// The buttons of the bar (position, encoding, line ending, counts) read in the text color of the bar too, not in the default black of a button.
				Button[] buttons = [.. view.FindVisualDescendants<Button>()];

				Assert.IsTrue(buttons.Length >= 4, "The bar shows its buttons.");

				foreach (Button button in buttons)
					Assert.AreEqual(foreground, ((SolidColorBrush)button.Foreground).Color, $"{id}: the button '{button.Content}' has the text color of the bar.");

				// The hover fill of a button is seen on the bar: the palette fill is made for the palette text and is invisible on a light editor under a light-text palette (Classic).
				var chrome = (FrameworkElement?)buttons[0].Template.FindName("Chrome", buttons[0]);

				Assert.IsNotNull(chrome, "The template of a status bar button has its chrome.");

				Color expectedOverlay = ((SolidColorBrush)StatusBarSurface.CreateHoverOverlay(foreground)).Color;

				await WpfTestHost.WaitUntilAsync(() => chrome.FindResource(StatusBarSurface.HoverOverlayKey) is SolidColorBrush { Color: var overlay } && overlay == expectedOverlay, $"the hover fill of {id} is the text color of its editor");

				Color hovered = StatusBarSurface.Composite(expectedOverlay, background);
				int difference = Math.Max(Math.Abs(hovered.R - background.R), Math.Max(Math.Abs(hovered.G - background.G), Math.Abs(hovered.B - background.B)));

				Assert.IsTrue(difference >= 12, $"{id}: a button under the pointer differs from the bar by {difference} levels at most.");

				Color softened = Color.FromRgb(Mix(foreground.R, background.R), Mix(foreground.G, background.G), Mix(foreground.B, background.B));
				Color expected = ArgumentHintBox.EnsureContrast(softened, background);

				await WpfTestHost.WaitUntilAsync(() => ((SolidColorBrush)((TextBlock)hint.Child).Foreground).Color == expected, $"the hint of {id} is worked out against the bar of that theme");

				ContrastReport.Record("StatusBar", "argument hint, default color", id, "hint on the bar of the studio", TombLib.WPF.Theming.ColorContrast.GetRatio(expected, background), ContrastReport.BodyText);
				ContrastReport.Record("StatusBar", "text of the bar", id, "editor text on editor background", TombLib.WPF.Theming.ColorContrast.GetRatio(foreground, background), ContrastReport.BodyText);
			}
		}
		finally
		{
			themes.ApplyStored();
		}

		static byte Mix(byte from, byte to)
			=> (byte)Math.Round(from + ((to - from) * 3 / 10.0));
	});

	[TestMethod]
	public void ATranslucentBar_IsMeasuredAsTheUserSeesIt_OverTheSurfaceBehindIt() => WpfTestHost.Run(() =>
	{
		// A user theme can give the editor a translucent background; the hint is clamped against the bar over the surface behind it, not against the color without its alpha.
		Color behind = DarkUI.WPF.ThemeTokens.Color("Color_Surface");
		Color translucent = Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF);
		Color seen = StatusBarSurface.Composite(translucent, behind);

		Assert.AreEqual(Color.FromRgb((byte)Math.Round((255 + behind.R) / 2.0), (byte)Math.Round((255 + behind.G) / 2.0), (byte)Math.Round((255 + behind.B) / 2.0)), seen);
		Assert.AreEqual(Colors.Red, StatusBarSurface.Composite(Colors.Red, behind), "An opaque color is not changed.");

		Color original = Color.FromRgb(0xEE, 0xEE, 0xEE);
		var box = new ArgumentHintBox();
		var bar = new WpfStatusBar { Background = new SolidColorBrush(translucent), Foreground = Brushes.Black, Items = { box } };
		var window = new Window { Content = bar, Width = 300, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		window.Show();

		try
		{
			box.SetHint(HintOf(active: 1), static _ => [new ScriptTextColor(0, 6, Color.FromRgb(0xEE, 0xEE, 0xEE))]);

			Color shown = ((SolidColorBrush)((TextBlock)box.Child).Inlines.OfType<Run>().Single(static run => run.Text == "Level=").Foreground).Color;

			Assert.AreEqual(ArgumentHintBox.EnsureContrast(original, seen), shown, "The clamp measures the bar over the surface behind it.");
		}
		finally
		{
			window.Content = null;
			window.Close();
		}
	});

	private static ArgumentHint HintOf(int? active)
		=> new("Level= Name, Data, Mode", [(7, 4), (13, 4), (19, 4)], active);

	// The counts are two links in one text, so the text is the one of its runs.
	private static TextBlock TextOf(StatusBarService bar, string id)
		=> (TextBlock)bar.Segments.Single(segment => segment.Id == id).Content;

	private sealed class OneSegment : IStatusBarContributor
	{
		public IEnumerable<StatusBarSegment> CreateSegments()
		{
			yield return new StatusBarSegment("mine", StatusBarZone.Center, 0, new TextBlock());
		}
	}
}

internal static class ArgumentHintBoxTestExtensions
{
	public static Run FindUnderlined(this ArgumentHintBox box)
		=> box.FindUnderlinedOrNull() ?? throw new AssertFailedException("No underlined text.");

	public static (int Start, string Text) FindUnderlinedSpan(this ArgumentHintBox box)
	{
		var text = (TextBlock)box.Child;
		int start = 0;

		foreach (Run run in text.Inlines.OfType<Run>())
		{
			if (run.TextDecorations.Count > 0)
				return (start, run.Text);

			start += run.Text.Length;
		}

		throw new AssertFailedException("No underlined text.");
	}

	public static Run? FindUnderlinedOrNull(this ArgumentHintBox box)
	{
		var text = (TextBlock)box.Child;

		return text.Inlines.OfType<Run>().FirstOrDefault(static run => run.TextDecorations.Count > 0);
	}
}
