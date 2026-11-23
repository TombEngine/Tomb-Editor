using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using Moq;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Wpf.SemanticTokens;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Media;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The semantic tokens of a language in the editor: the theme of the view styles them, with no resolver set by the application.
/// </summary>
[TestClass]
public class ScriptSemanticColoursTests
{
	private const string Text = "[Level]\nName= Caves\nCustomize= CUST_KEEP_LARA_HP";

	private static readonly ScriptResourceLocator s_resources = new(AppContext.BaseDirectory);
	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Scripts\script.txt");

	[TestMethod]
	public void ATheme_ColoursTheSemanticTokensOfTheLanguage_AndTheNextThemeRecoloursThem() => WpfTest.Run(async () =>
	{
		using Harness harness = new();

		// The grammar colours the text first; the semantic tokens of the service are on top: a command it knows as an NG command, and a mnemonic.
		harness.View.Theme = ThemeProbe.GetTheme("tombide.vs15");

		await harness.WaitForAsync(() => harness.ColorAt("Customize") == "#00FF7F", "the semantic token of the NG command to be painted (VS15)");

		Assert.AreEqual("#DA70D6", harness.ColorAt("CUST_KEEP_LARA_HP"), "a mnemonic: the References colour");
		Assert.AreEqual("#66CDAA", harness.ColorAt("Name"), "the command that the tokens leave to the grammar");

		harness.View.Theme = ThemeProbe.GetTheme("tombide.monokai");

		await harness.WaitForAsync(() => harness.ColorAt("Customize") == "#66D9EF", "the next theme to restyle the token (Monokai)");
	});

	[TestMethod]
	public void ANoTheme_PaintsNoSemanticToken_AndAnExplicitResolverWinsOverTheTheme() => WpfTest.Run(async () =>
	{
		using Harness harness = new();

		await harness.IdleAsync();

		Assert.IsNull(harness.View.RequireSession().SemanticTokens, "no theme, no resolver");

		harness.View.Theme = ThemeProbe.GetTheme("tombide.vs15");

		Assert.IsNotNull(harness.View.RequireSession().SemanticTokens);

		Mock<ISemanticTokenStyleResolver> resolver = new();

		harness.View.SemanticTokenStyles = resolver.Object;

		Assert.IsNotNull(harness.View.RequireSession().SemanticTokens);

		harness.View.SemanticTokenStyles = null;

		Assert.IsNotNull(harness.View.RequireSession().SemanticTokens, "the theme styles the tokens again");

		harness.View.Theme = null;

		Assert.IsNull(harness.View.RequireSession().SemanticTokens);
	});

	[TestMethod]
	public void AnotherLanguage_KeepsTheThemeForItsTokens() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateDetachedView();

		view.Theme = ThemeProbe.GetTheme("tombide.vs15");

		ScriptEditorFixture.FakeLanguage other = fixture.CreateLanguage("other", ScriptEditorFixture.DefaultConfiguration);

		view.Attach(fixture.Uri, new LanguageFeatures { SemanticTokens = Source([]) }, other);

		Assert.IsNotNull(view.RequireSession().SemanticTokens, "a view that changed its language keeps the theme");
	});

	private static ISemanticTokensSource Source(IReadOnlyList<SemanticToken> tokens)
	{
		Mock<ISemanticTokensSource> source = new();

		source.Setup(static tokenSource => tokenSource.GetSemanticTokens(It.IsAny<DocumentUri>())).Returns(new SemanticTokensSnapshot(tokens, version: null));

		return source.Object;
	}

	private sealed class Harness : IDisposable
	{
		private readonly Window _window;

		public Harness()
		{
			View = new ScriptEditorView("script.txt #1", new ClassicScriptLanguage(), s_resources);
			View.Editor.Text = Text;

			// The tokens that the language service would publish for the text: the exact kind of three words.
			View.Attach(
				s_uri,
				new LanguageFeatures
				{
					SemanticTokens = Source(
					[
						new SemanticToken(Range("[Level]"), "section"),
						new SemanticToken(Range("Customize"), "ngCommand"),
						new SemanticToken(Range("CUST_KEEP_LARA_HP"), "constant")
					])
				});

			_window = new Window
			{
				Content = View,
				Width = 1000,
				Height = 700,
				Left = -4000,
				Top = 0,
				ShowInTaskbar = false,
				ShowActivated = false
			};

			_window.Show();
		}

		public ScriptEditorView View { get; }

		public Task IdleAsync()
			=> System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeAsync(static () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle).Task;

		public Task WaitForAsync(Func<bool> condition, string because)
			=> WpfTest.WaitUntilAsync(condition, TimeSpan.FromSeconds(20), because);

		public string ColorAt(string piece)
		{
			int offset = View.Editor.Text.IndexOf(piece, StringComparison.Ordinal);

			if (offset < 0)
				return "none";

			TextView textView = View.Editor.TextArea.TextView;
			DocumentLine line = View.Editor.Document.GetLineByOffset(offset);
			int column = offset - line.Offset;

			if (textView.GetVisualLine(line.LineNumber) is not { } visualLine)
				return "none";

			foreach (VisualLineElement element in visualLine.Elements)
			{
				if (column >= element.RelativeTextOffset && column < element.RelativeTextOffset + element.DocumentLength)
					return element.TextRunProperties?.ForegroundBrush is SolidColorBrush brush ? $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}" : "none";
			}

			return "none";
		}

		public void Dispose()
		{
			_window.Content = null;
			_window.Close();
			View.Dispose();
		}

		private TextRange Range(string piece)
			=> new(View.Editor.Text.IndexOf(piece, StringComparison.Ordinal), piece.Length);
	}
}
