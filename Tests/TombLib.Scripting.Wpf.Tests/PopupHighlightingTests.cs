using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The fenced code of the Markdown in the popups (the hover, the signature help and the documentation of a completion item) is coloured by the highlighter of the editor: the grammar of the
/// language that the fence names, the grammar of the document for an untagged fence, and the colours of the colour theme of the editor.
/// </summary>
[TestClass]
public class PopupHighlightingTests
{
	private static readonly ScriptResourceLocator s_resources = new(AppContext.BaseDirectory);

	private static readonly DocumentUri s_documentUri = DocumentUri.FromLocalPath(@"C:\Scripts\script.txt");

	private static string IrisScriptGrammar()
		=> new IrisScriptLanguage().Assets.ResolveGrammar(s_resources) ?? throw new AssertFailedException("IrisScript has no grammar.");

	// A view of the IrisScript language with the colour theme of the tests, which a popup renders its Markdown for.
	private static ScriptEditorView CreateView(ScriptEditorServices? services = null)
	{
		var view = new ScriptEditorView("popup.txt #1", new IrisScriptLanguage(), s_resources, services);

		view.Theme = ScriptHighlightingTestsTheme.Create();
		view.Attach(s_documentUri, LanguageFeatures.None);

		return view;
	}

	// The code block of the Markdown, shown in a window so that its editor is loaded.
	private static (Window Window, TextEditor CodeBlock) ShowCodeBlock(ScriptEditorView view, string markdown)
	{
		FrameworkElement content = view.Presentation.RenderMarkdown(markdown);
		var window = new Window { Content = content, Width = 600, Height = 300, Left = -4000, Top = 0, ShowInTaskbar = false, ShowActivated = false };

		window.Show();
		window.UpdateLayout();

		return (window, FindCodeBlock(content) ?? throw new AssertFailedException("The Markdown has no code block."));
	}

	private static TextEditor? FindCodeBlock(object node)
	{
		if (node is TextEditor editor)
			return editor;

		if (node is FlowDocumentScrollViewer { Document: { } document })
			return FindCodeBlock(document);

		if (node is BlockUIContainer { Child: { } hosted })
			return FindCodeBlock(hosted);

		if (node is DependencyObject element)
		{
			foreach (object child in LogicalTreeHelper.GetChildren(element))
			{
				if (FindCodeBlock(child) is { } found)
					return found;
			}
		}

		return null;
	}

	// The colour, as #RRGGBB, of the first character of a piece of the text of the code block, or none while it is not coloured.
	private static string ColorAt(TextEditor editor, string piece)
	{
		int offset = editor.Text.IndexOf(piece, StringComparison.Ordinal);
		DocumentLine line = editor.Document.GetLineByOffset(offset);
		VisualLine? visualLine = editor.TextArea.TextView.GetVisualLine(line.LineNumber);

		if (visualLine is null)
			return "none";

		int column = offset - line.Offset;

		foreach (VisualLineElement element in visualLine.Elements)
		{
			if (column >= element.RelativeTextOffset && column < element.RelativeTextOffset + element.DocumentLength)
				return element.TextRunProperties?.ForegroundBrush is SolidColorBrush brush ? $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}" : "none";
		}

		return "none";
	}

	[TestMethod]
	public void AFenceThatNamesTheLanguageOfTheEditor_IsColouredWithTheThemeOfTheEditor() => WpfTest.Run(async () =>
	{
		using ScriptEditorView view = CreateView();
		(Window window, TextEditor block) = ShowCodeBlock(view, "```irisScript\n[Level]\nName= Caves\n```");

		try
		{
			await WpfTest.WaitUntilAsync(() => ColorAt(block, "[Level]") == ScriptHighlightingTestsTheme.SectionColor, because: "the section of the fence to take the colour of the theme");

			Assert.AreEqual(ScriptHighlightingTestsTheme.CommandColor, ColorAt(block, "Name"));
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void AnUntaggedFence_IsCodeOfTheDocument() => WpfTest.Run(async () =>
	{
		using ScriptEditorView view = CreateView();
		(Window window, TextEditor block) = ShowCodeBlock(view, "```\n[Level]\nName= Caves\n```");

		try
		{
			await WpfTest.WaitUntilAsync(() => ColorAt(block, "[Level]") == ScriptHighlightingTestsTheme.SectionColor, because: "the section of the untagged fence to take the colour of the theme");
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void AFenceThatNamesAnotherLanguageOfTheApplication_IsColouredByThatGrammar() => WpfTest.Run(async () =>
	{
		string? asked = null;

		using ScriptEditorView view = CreateView(new ScriptEditorServices
		{
			DocumentIdentity = new(),
			ResolveGrammar = name =>
			{
				asked = name;

				return name == "other" ? IrisScriptGrammar() : null;
			},
		});

		(Window window, TextEditor block) = ShowCodeBlock(view, "```other\n[Level]\n```");

		try
		{
			await WpfTest.WaitUntilAsync(() => ColorAt(block, "[Level]") == ScriptHighlightingTestsTheme.SectionColor, because: "the section of the fence to take the colour of the grammar that the application gave");

			Assert.AreEqual("other", asked);
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void AFenceThatNamesNoLanguageTheApplicationKnows_IsLeftToTheRenderer() => WpfTest.Run(async () =>
	{
		using ScriptEditorView view = CreateView();
		(Window window, TextEditor block) = ShowCodeBlock(view, "```nothing\n[Level]\n```");

		try
		{
			// The tokenizer needs no time to answer for a grammar that is not used, so a moment of waiting shows that it never colours the text.
			await Task.Delay(1000);

			Assert.AreNotEqual(ScriptHighlightingTestsTheme.SectionColor, ColorAt(block, "[Level]"));
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	public void AnIndentedBlock_IsLeftToTheRenderer() => WpfTest.Run(async () =>
	{
		using ScriptEditorView view = CreateView();
		(Window window, TextEditor block) = ShowCodeBlock(view, "Text.\n\n    [Level]\n    Name= Caves\n");

		try
		{
			await Task.Delay(1000);

			Assert.AreNotEqual(ScriptHighlightingTestsTheme.SectionColor, ColorAt(block, "[Level]"));
		}
		finally
		{
			window.Close();
		}
	});
}
