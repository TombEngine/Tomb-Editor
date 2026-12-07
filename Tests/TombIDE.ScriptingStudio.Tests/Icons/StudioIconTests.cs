using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.Text.Diagnostics;
using System.Windows;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Icons;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Icons;

/// <summary>
/// The icons that the studio draws itself (visual pass 5): every one is a frozen 16 pixel image in the colours that the palette gives, never a fixed
/// colour, and every severity and kind of a completion item or a symbol has one. The three severities are the shared icons of <c>TombLib.Icons</c>.
/// </summary>
[TestClass]
public class StudioIconTests
{
	[TestMethod]
	public void EveryIcon_IsAFrozenSquareImage_ThatAsksTheLookupForItsColours()
	{
		foreach (StudioIcon icon in Enum.GetValues<StudioIcon>().Except([StudioIcon.Error, StudioIcon.Warning, StudioIcon.Information]))
		{
			var asked = new List<string>();

			DrawingImage image = StudioIconDrawings.Create(icon, key =>
			{
				asked.Add(key);

				return Colors.Fuchsia;
			});

			Assert.IsTrue(image.IsFrozen, icon.ToString());
			Assert.AreEqual(16.0, image.Width, icon.ToString());
			Assert.AreEqual(16.0, image.Height, icon.ToString());
			Assert.IsTrue(asked.Count > 0 && asked.All(static key => key.StartsWith("Color_Text", StringComparison.Ordinal)), icon + " reads palette tokens only.");
		}
	}

	[TestMethod]
	public void TheSeverityIcons_TakeTheColoursOfThePalette_AndFollowASwapOfIt() => WpfTestHost.RunAsync(async () =>
	{
		await Task.CompletedTask;

		DarkUI.WPF.ThemeManager.Apply(DarkUI.WPF.Theme.Dark);

		ImageSource dark = StudioIcons.Get(StudioIcon.Error);

		DarkUI.WPF.ThemeManager.Apply(DarkUI.WPF.Theme.Light);

		ImageSource light = StudioIcons.Get(StudioIcon.Error);

		DarkUI.WPF.ThemeManager.Apply(DarkUI.WPF.Theme.Dark);

		Assert.AreNotSame(dark, light, "The palette changed, so the image is drawn again.");
		Assert.AreEqual(Fill(dark), ((SolidColorBrush)Application.Current.FindResource("Brush_Text_Error")).Color);
		Assert.AreEqual(Fill(light), Color.FromRgb(0xC0, 0x2A, 0x0C), "The error colour of the Light palette (Color_Text_Error in the darkui section of the Light theme file).");
	});

	[TestMethod]
	public void TheMessageBoxIcons_FollowAThemeSwitch() => WpfTestHost.RunAsync(async () =>
	{
		await Task.CompletedTask;

		DarkUI.WPF.ThemeManager.Apply(DarkUI.WPF.Theme.Dark);
		WpfTestHost.Flush();

		ImageSource icon = CustomMessageBox.WPF.CMessageBox.ErrorIconOverride!;
		Color dark = Fill(icon);

		DarkUI.WPF.ThemeManager.Apply(DarkUI.WPF.Theme.Light);
		WpfTestHost.Flush();

		// The override is an image that follows the theme, so it is the same image with another drawing.
		Assert.AreEqual(Fill(CustomMessageBox.WPF.CMessageBox.ErrorIconOverride!), Color.FromRgb(0xC0, 0x2A, 0x0C), "The error icon of a box opened on the Light palette has the error color of that palette.");
		Assert.AreNotEqual(dark, Fill(icon), "The override changed with the theme.");

		DarkUI.WPF.ThemeManager.Apply(DarkUI.WPF.Theme.Dark);
		WpfTestHost.Flush();

		Assert.AreEqual(dark, Fill(CustomMessageBox.WPF.CMessageBox.ErrorIconOverride!), "and the Dark colors come back with the Dark palette.");
	});

	[TestMethod]
	public void TheKindsOfCompletionItemsAndSymbolsHaveTheirIcons()
	{
		Assert.AreEqual(StudioIcon.Callable, SymbolIcons.For(CompletionItemKind.Function));
		Assert.AreEqual(StudioIcon.Callable, SymbolIcons.For(CompletionItemKind.Method));
		Assert.AreEqual(StudioIcon.Variable, SymbolIcons.For(CompletionItemKind.Variable));
		Assert.AreEqual(StudioIcon.Type, SymbolIcons.For(CompletionItemKind.Class));
		Assert.AreEqual(StudioIcon.Module, SymbolIcons.For(CompletionItemKind.Module));
		Assert.AreEqual(StudioIcon.Keyword, SymbolIcons.For(CompletionItemKind.Keyword));
		Assert.AreEqual(StudioIcon.Snippet, SymbolIcons.For(CompletionItemKind.Snippet));
		Assert.AreEqual(StudioIcon.Text, SymbolIcons.For(CompletionItemKind.Text));

		Assert.AreEqual(StudioIcon.Callable, SymbolIcons.For(DocumentSymbolKind.Function));
		Assert.AreEqual(StudioIcon.Variable, SymbolIcons.For(DocumentSymbolKind.Variable));
		Assert.AreEqual(StudioIcon.Constant, SymbolIcons.For(DocumentSymbolKind.Constant));
		Assert.AreEqual(StudioIcon.Module, SymbolIcons.For(DocumentSymbolKind.Module));

		Assert.AreEqual(StudioIcon.Error, SymbolIcons.For(DiagnosticSeverity.Error));
		Assert.AreEqual(StudioIcon.Warning, SymbolIcons.For(DiagnosticSeverity.Warning));
		Assert.AreEqual(StudioIcon.Information, SymbolIcons.For(DiagnosticSeverity.Information));
		Assert.AreEqual(StudioIcon.Hint, SymbolIcons.For(DiagnosticSeverity.Hint));
	}

	[TestMethod]
	public void AKeyNamesAnIcon_OnlyWhenItIsOne()
	{
		Assert.IsNotNull(StudioIcons.Resolve(StudioIcons.GetKey(StudioIcon.Callable)));
		Assert.IsNull(StudioIcons.Resolve("file:x.txt"));
		Assert.IsNull(StudioIcons.Resolve(null));
	}

	private static Color Fill(ImageSource image)
		=> FindFill(((DrawingImage)image).Drawing) ?? throw new AssertFailedException("The image has no filled shape.");

	private static Color? FindFill(Drawing drawing)
	{
		switch (drawing)
		{
			case GeometryDrawing { Brush: SolidColorBrush { Color.A: > 0 } brush }:
				return brush.Color;

			case DrawingGroup group:
				return group.Children.Select(FindFill).FirstOrDefault(static color => color is not null);

			default:
				return null;
		}
	}
}
