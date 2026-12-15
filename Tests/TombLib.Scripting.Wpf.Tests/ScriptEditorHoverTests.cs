using Moq;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Documents;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Features;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The hover of the editor: what the provider's answer and the diagnostic under the caret become in the popup, and that the
/// popup follows the answer (a language that has no hover, a stale answer, a failing provider).
/// </summary>
[TestClass]
public class ScriptEditorHoverTests
{
	private static Mock<IHoverProvider> CreateProvider(string? content)
	{
		Mock<IHoverProvider> provider = new();

		provider.Setup(static hover => hover.GetHoverAsync(It.IsAny<HoverRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(content is null ? null : new HoverInformation(content));

		return provider;
	}

	private static ScriptEditorView CreateShownView(ScriptEditorFixture fixture, LanguageFeatures features, string text = "foo bar baz")
	{
		ScriptEditorView view = fixture.CreateView(features, text);

		fixture.Show(view);
		view.Editor.TextArea.Focus();

		return view;
	}

	[TestMethod]
	public void ShowHover_ShowsTheAnswerOfTheProviderForTheCaretOffset() => WpfTest.Run(async () =>
	{
		Mock<IHoverProvider> provider = CreateProvider("**Fog** sets the colour of the fog.");

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Hover = provider.Object });

		view.Editor.CaretOffset = 5;

		Assert.IsTrue(await view.ShowHoverAsync());
		Assert.IsTrue(view.RequireSession().Hover.Required().IsOpen);
		provider.Verify(
			static hover => hover.GetHoverAsync(It.Is<HoverRequest>(request => request.HoveredOffset == 5 && request.DocumentText == "foo bar baz"), It.IsAny<CancellationToken>()),
			Times.Once);
	});

	[TestMethod]
	public void ShowHover_WithNothingToShow_ShowsNothingAndClosesWhatWasOpen() => WpfTest.Run(async () =>
	{
		Mock<IHoverProvider> provider = CreateProvider("Something");

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Hover = provider.Object });

		view.Editor.CaretOffset = 1;

		Assert.IsTrue(await view.ShowHoverAsync());

		provider.Setup(static hover => hover.GetHoverAsync(It.IsAny<HoverRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync((HoverInformation?)null);

		Assert.IsFalse(await view.ShowHoverAsync());
		Assert.IsFalse(view.RequireSession().Hover.Required().IsOpen);
	});

	[TestMethod]
	public void ShowHover_WithAFailingProvider_ShowsTheDiagnosticAndNeverThrows() => WpfTest.Run(async () =>
	{
		Mock<IHoverProvider> provider = new();

		provider.Setup(static hover => hover.GetHoverAsync(It.IsAny<HoverRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("The server stopped."));

		Mock<IDiagnosticsSource> source = new();
		Diagnostic diagnostic = new(DiagnosticSeverity.Error, "Unknown command", new Nickelony.CodeKit.Text.TextRange(4, 3));

		source.Setup(static diagnostics => diagnostics.GetDiagnostics(It.IsAny<DocumentUri>())).Returns(new DiagnosticsSnapshot([diagnostic], null));

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Hover = provider.Object, DiagnosticsSource = source.Object });

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Diagnostics.Required().FindAt(5) is not null, because: "the diagnostic");

		view.Editor.CaretOffset = 5;

		Assert.IsTrue(await view.ShowHoverAsync(), "the diagnostic is shown although the provider failed");

		view.Editor.CaretOffset = 0;

		Assert.IsFalse(await view.ShowHoverAsync(), "nothing is shown where the provider failed and there is no diagnostic");
	});

	[TestMethod]
	public void ALinkOfACustomScheme_IsNeverHandedToTheShell()
	{
		// The shell would start whatever application is registered for the scheme, or ask the user to pick one.
		Assert.IsFalse(HoverFeature.OpenInBrowser(new Uri("tide-hover://script-catalog/Fog")));
		Assert.IsFalse(HoverFeature.OpenInBrowser(new Uri("file:///C:/Windows/notepad.exe")));
	}

	[TestMethod]
	public void ShowHover_AnAnswerThatArrivesAfterTheCaretMoved_IsDropped() => WpfTest.Run(async () =>
	{
		TaskCompletionSource<HoverInformation?> answer = new();
		Mock<IHoverProvider> provider = new();

		provider.Setup(static hover => hover.GetHoverAsync(It.IsAny<HoverRequest>(), It.IsAny<CancellationToken>())).Returns(answer.Task);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Hover = provider.Object });

		view.Editor.CaretOffset = 1;

		Task<bool> shown = view.ShowHoverAsync();

		view.Editor.CaretOffset = 6;
		answer.SetResult(new HoverInformation("late"));

		Assert.IsFalse(await shown);
		Assert.IsFalse(view.RequireSession().Hover.Required().IsOpen);
	});

	[TestMethod]
	public void ShowHover_ANewerRequestCancelsTheOlderOne() => WpfTest.Run(async () =>
	{
		TaskCompletionSource<HoverInformation?> first = new();
		CancellationToken firstToken = default;
		int calls = 0;
		Mock<IHoverProvider> provider = new();

		provider.Setup(static hover => hover.GetHoverAsync(It.IsAny<HoverRequest>(), It.IsAny<CancellationToken>()))
			.Returns((HoverRequest _, CancellationToken token) =>
			{
				if (++calls == 1)
				{
					firstToken = token;

					return first.Task;
				}

				return Task.FromResult<HoverInformation?>(new HoverInformation("second"));
			});

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Hover = provider.Object });

		view.Editor.CaretOffset = 1;

		Task<bool> older = view.ShowHoverAsync();

		Assert.IsTrue(await view.ShowHoverAsync());
		Assert.IsTrue(firstToken.IsCancellationRequested, "the older request was cancelled");

		first.SetResult(new HoverInformation("first"));

		Assert.IsFalse(await older);
		Assert.IsTrue(view.RequireSession().Hover.Required().IsOpen);
	});

	[TestMethod]
	public void Content_ShowsTheHoverOfTheLanguageAndTheDiagnosticAsOneDocument() => WpfTest.Run(() =>
	{
		Diagnostic diagnostic = new(DiagnosticSeverity.Warning, "Unknown command Frog", new Nickelony.CodeKit.Text.TextRange(0, 3));

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Hover = CreateProvider("x").Object });
		HoverFeature hover = view.RequireSession().Hover.Required();

		string both = VisualText.Read(hover.BuildContent(new HoverInformation("**Fog** sets the colour."), diagnostic));
		string onlyHover = VisualText.Read(hover.BuildContent(new HoverInformation("**Fog** sets the colour."), null));
		string onlyDiagnostic = VisualText.Read(hover.BuildContent(null, diagnostic));

		StringAssert.Contains(both, "Fog");
		StringAssert.Contains(both, "sets the colour");
		StringAssert.Contains(both, "Unknown command Frog");
		StringAssert.Contains(onlyHover, "sets the colour");
		Assert.IsFalse(onlyHover.Contains("Unknown command", StringComparison.Ordinal));
		StringAssert.Contains(onlyDiagnostic, "Unknown command Frog");
		Assert.IsTrue(both.IndexOf("sets the colour", StringComparison.Ordinal) < both.IndexOf("Unknown command", StringComparison.Ordinal), "the diagnostic comes last");
	});

	[TestMethod]
	public void Content_AddsTheLinkOfTheHost_ToAHoverThatHasASymbol_AndToNoOther() => WpfTest.Run(() =>
	{
		var services = new ScriptEditorServices
		{
			IdentityPolicy = new(),
			CreateHoverLink = static (_, information) => information.SymbolName is { } symbol ? new ScriptHoverLink("Open in Script Catalog", new Uri("tide-catalog://lookup/" + symbol)) : null
		};

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Hover = CreateProvider("x").Object }, "foo bar baz", services);

		fixture.Show(view);

		HoverFeature hover = view.RequireSession().Hover.Required();

		string withLink = VisualText.Read(hover.BuildContent(new HoverInformation("**Fog** sets the colour.") { SymbolName = "Fog" }, null));
		string withoutSymbol = VisualText.Read(hover.BuildContent(new HoverInformation("**Fog** sets the colour."), null));

		StringAssert.Contains(withLink, "Open in Script Catalog");
		Assert.IsFalse(withoutSymbol.Contains("Open in Script Catalog", StringComparison.Ordinal), "A hover with no symbol gets no link.");
	});

	// The offset of "bar" in the text of the views below, which the pointer addresses while the caret rests at the start.
	private const int HoveredOffset = 5;

	private static IEnumerable<Hyperlink> LinksOf(DependencyObject root)
	{
		foreach (object child in LogicalTreeHelper.GetChildren(root))
		{
			if (child is Hyperlink link)
				yield return link;

			if (child is DependencyObject dependencyChild)
			{
				foreach (Hyperlink nested in LinksOf(dependencyChild))
					yield return nested;
			}
		}
	}

	private static void Click(Hyperlink link)
		=> link.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));

	[TestMethod]
	public void Content_OffersGoToDefinitionAndFindReferences_WithTheirShortcutsAsSecondaryText() => WpfTest.Run(() =>
	{
		var services = new ScriptEditorServices
		{
			IdentityPolicy = new(),
			GetHoverActionShortcut = static action => action == ScriptHoverAction.GoToDefinition ? "F12" : "Shift+F12",
			FindReferencesAtAsync = static (_, _, _) => Task.CompletedTask
		};

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(
			new LanguageFeatures { Hover = CreateProvider("x").Object, Definitions = Mock.Of<IDefinitionProvider>(), References = Mock.Of<IReferenceProvider>() },
			"foo bar baz",
			services);

		fixture.Show(view);

		HoverFeature hover = view.RequireSession().Hover.Required();
		UIElement content = hover.BuildContent(new HoverInformation("**Fog** sets the colour.") { SymbolName = "Fog" }, null, HoveredOffset);
		string text = VisualText.Read(content);

		StringAssert.Contains(text, "Go to Definition");
		StringAssert.Contains(text, "(F12)");
		StringAssert.Contains(text, "Find References");
		StringAssert.Contains(text, "(Shift+F12)");
		CollectionAssert.AreEqual(new[] { "Go to Definition", "Find References" }, LinksOf(content).Select(static link => string.Concat(link.Inlines.OfType<Run>().Select(static run => run.Text))).ToArray());
	});

	[TestMethod]
	public void Content_LeavesOutALinkThatTheLanguageOrTheHostCannotAnswer_AndAddsNoneToADiagnosticAlone() => WpfTest.Run(() =>
	{
		Diagnostic diagnostic = new(DiagnosticSeverity.Warning, "Unknown command Frog", new Nickelony.CodeKit.Text.TextRange(0, 3));
		var withHost = new ScriptEditorServices { IdentityPolicy = new(), FindReferencesAtAsync = static (_, _, _) => Task.CompletedTask };

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView definitionsOnly = fixture.CreateView(new LanguageFeatures { Hover = CreateProvider("x").Object, Definitions = Mock.Of<IDefinitionProvider>() }, "foo bar baz", withHost);
		using ScriptEditorView referencesWithoutHost = fixture.CreateView(new LanguageFeatures { Hover = CreateProvider("x").Object, References = Mock.Of<IReferenceProvider>() }, "foo bar baz");

		fixture.Show(definitionsOnly);

		string onlyDefinition = VisualText.Read(definitionsOnly.RequireSession().Hover.Required().BuildContent(new HoverInformation("Fog"), null, HoveredOffset));

		StringAssert.Contains(onlyDefinition, "Go to Definition");
		Assert.IsFalse(onlyDefinition.Contains("Find References", StringComparison.Ordinal), "The language has no references.");

		string onlyDiagnostic = VisualText.Read(definitionsOnly.RequireSession().Hover.Required().BuildContent(null, diagnostic, HoveredOffset));

		Assert.IsFalse(onlyDiagnostic.Contains("Go to Definition", StringComparison.Ordinal), "A diagnostic is no item to go to.");

		fixture.Show(referencesWithoutHost);

		string withoutHost = VisualText.Read(referencesWithoutHost.RequireSession().Hover.Required().BuildContent(new HoverInformation("Fog"), null, HoveredOffset));

		Assert.IsFalse(withoutHost.Contains("Find References", StringComparison.Ordinal), "The host cannot show the references.");
	});

	[TestMethod]
	public void TheLinks_ActOnTheHoveredItem_NeverOnTheCaret() => WpfTest.Run(async () =>
	{
		List<int> definitionOffsets = [];
		List<int> referenceOffsets = [];
		Mock<IDefinitionProvider> definitions = new();
		Mock<IReferenceProvider> references = new();

		definitions.Setup(static provider => provider.GetDefinitionAsync(It.IsAny<DefinitionRequest>(), It.IsAny<CancellationToken>()))
			.Callback((DefinitionRequest request, CancellationToken _) => definitionOffsets.Add(request.SymbolOffset ?? -1))
			.ReturnsAsync((DefinitionLocation?)null);

		var services = new ScriptEditorServices
		{
			IdentityPolicy = new(),
			FindReferencesAtAsync = (_, offset, _) =>
			{
				referenceOffsets.Add(offset);

				return Task.CompletedTask;
			}
		};

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Hover = CreateProvider("x").Object, Definitions = definitions.Object, References = references.Object }, "foo bar baz", services);

		fixture.Show(view);

		view.Editor.CaretOffset = 0;

		UIElement content = view.RequireSession().Hover.Required().BuildContent(new HoverInformation("Fog") { SymbolName = "Fog" }, null, HoveredOffset);
		List<Hyperlink> links = [.. LinksOf(content)];

		Click(links[0]);

		await WpfTest.WaitUntilAsync(() => definitionOffsets.Count == 1, because: "the definition of the hovered item to be asked for");

		Click(links[1]);

		await WpfTest.WaitUntilAsync(() => referenceOffsets.Count == 1, because: "the references of the hovered item to be asked for");

		Assert.AreEqual(HoveredOffset, definitionOffsets[0], "Go to Definition asks for the item under the pointer.");
		Assert.AreEqual(HoveredOffset, referenceOffsets[0], "Find References lists the item under the pointer.");
		Assert.AreEqual(0, view.Editor.CaretOffset, "The caret is where it was.");
	});

	[TestMethod]
	public void AClickOnALink_ClosesThePopup() => WpfTest.Run(async () =>
	{
		Mock<IDefinitionProvider> definitions = new();

		definitions.Setup(static provider => provider.GetDefinitionAsync(It.IsAny<DefinitionRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((DefinitionLocation?)null);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Hover = CreateProvider("x").Object, Definitions = definitions.Object });

		Assert.IsTrue(await view.ShowHoverAsync());

		HoverFeature hover = view.RequireSession().Hover.Required();

		Assert.IsTrue(hover.IsOpen, "The popup is open before the click.");

		Click(LinksOf(hover.BuildContent(new HoverInformation("Fog"), null)).Single());

		Assert.IsFalse(hover.IsOpen, "The popup closes at the click, before the action runs on.");
	});

	[TestMethod]
	public void BuildContent_ForARequestOfTheKeyboard_GivesTheLinksTheCaretOffset() => WpfTest.Run(async () =>
	{
		List<int> definitionOffsets = [];
		Mock<IDefinitionProvider> definitions = new();

		definitions.Setup(static provider => provider.GetDefinitionAsync(It.IsAny<DefinitionRequest>(), It.IsAny<CancellationToken>()))
			.Callback((DefinitionRequest request, CancellationToken _) => definitionOffsets.Add(request.SymbolOffset ?? -1))
			.ReturnsAsync((DefinitionLocation?)null);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Hover = CreateProvider("x").Object, Definitions = definitions.Object });

		view.Editor.CaretOffset = 9;

		Assert.IsTrue(await view.ShowHoverAsync());

		HoverFeature hover = view.RequireSession().Hover.Required();

		// A request of the keyboard addresses the caret.
		Click(LinksOf(hover.BuildContent(new HoverInformation("Fog"), null)).Single());

		await WpfTest.WaitUntilAsync(() => definitionOffsets.Count == 1, because: "the definition of the hovered item to be asked for");

		Assert.AreEqual(9, definitionOffsets[0]);
	});

	[TestMethod]
	public void ShowHover_ForALanguageWithNoHoverAndNoDiagnostics_HasNoPopup() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, LanguageFeatures.None);

		Assert.IsNull(view.RequireSession().Hover);
		Assert.IsFalse(await view.ShowHoverAsync());
	});
}
