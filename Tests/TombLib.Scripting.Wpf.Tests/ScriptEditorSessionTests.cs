using Moq;
using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.CodeLenses;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Controllers.CodeLenses;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.DocumentColors;
using Nickelony.CodeKit.LanguageFeatures.DocumentHighlights;
using Nickelony.CodeKit.LanguageFeatures.DocumentLinks;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.InlayHints;
using Nickelony.CodeKit.LanguageFeatures.InlineCompletions;
using Nickelony.CodeKit.LanguageFeatures.InlineValues;
using Nickelony.CodeKit.LanguageFeatures.LinkedEditing;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.LanguageFeatures.SelectionRanges;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Hover;
using Nickelony.CodeKit.LanguageFeatures.Wpf.SemanticTokens;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.CodeKit.Text.Editing;
using Nickelony.Toolkit.ColorSpaces;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Threading;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Features;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The controllers that the editor host creates from the providers of a binding: which provider gets which controller, what the
/// settings switch off, and what the controllers do with fake providers.
/// </summary>
[TestClass]
public class ScriptEditorSessionTests
{
	private static readonly ScriptEditorServices s_applyingEdits = new() { IdentityPolicy = new(), ApplyEditAsync = static _ => Task.FromResult(true) };

	private static ISemanticTokensSource CreateTokenSource()
	{
		Mock<ISemanticTokensSource> source = new();

		source.Setup(static tokens => tokens.GetSemanticTokens(It.IsAny<DocumentUri>())).Returns(SemanticTokensSnapshot.Empty);

		return source.Object;
	}

	private static LanguageFeatures CreateFullFeatures() => new()
	{
		Completion = Mock.Of<ICompletionProvider>(),
		Hover = Mock.Of<IHoverProvider>(),
		SignatureHelp = Mock.Of<ISignatureHelpProvider>(),
		CodeActions = Mock.Of<ICodeActionProvider>(),
		Diagnostics = Mock.Of<IDiagnosticsProvider>(),
		Formatting = Mock.Of<IFormattingProvider>(),
		RangeFormatting = Mock.Of<IRangeFormattingProvider>(),
		OnTypeFormatting = Mock.Of<IOnTypeFormattingProvider>(),
		Rename = Mock.Of<IRenameProvider>(),
		Definitions = Mock.Of<IDefinitionProvider>(),
		TypeDefinitions = Mock.Of<ITypeDefinitionProvider>(),
		Declarations = Mock.Of<IDeclarationProvider>(),
		Implementations = Mock.Of<IImplementationProvider>(),
		References = Mock.Of<IReferenceProvider>(),
		DocumentHighlights = Mock.Of<IDocumentHighlightProvider>(),
		SelectionRanges = Mock.Of<ISelectionRangeProvider>(),
		DocumentLinks = Mock.Of<IDocumentLinkProvider>(),
		InlayHints = Mock.Of<IInlayHintProvider>(),
		InlineCompletions = Mock.Of<IInlineCompletionProvider>(),
		CodeLenses = Mock.Of<ICodeLensProvider>(),
		DocumentColors = Mock.Of<IDocumentColorProvider>(),
		LinkedEditing = Mock.Of<ILinkedEditingRangeProvider>(),
		InlineValues = Mock.Of<IInlineValueProvider>(),
		Folding = Mock.Of<IFoldingRangeProvider>()
	};

	[TestMethod]
	public void AFaultOfTheOnTypeFormatter_IsLoggedAsAWarning_NotLost() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		FaultLogger logger = new();
		Mock<IOnTypeFormattingProvider> provider = new();

		provider.As<IOnTypeFormattingTriggerCharacters>().SetupGet(static characters => characters.TriggerCharacters).Returns([';']);
		provider.Setup(static formatter => formatter.GetOnTypeFormattingEditsAsync(It.IsAny<OnTypeFormattingRequest>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("The formatter failed."));

		using ScriptEditorView view = fixture.CreateView(
			new LanguageFeatures { OnTypeFormatting = provider.Object },
			"text",
			new ScriptEditorServices { IdentityPolicy = new(), Logger = logger });

		view.Editor.Focus();
		view.Editor.TextArea.PerformTextInput(";");

		await WpfTest.WaitUntilAsync(() => logger.Warnings > 0, because: "the fault of the formatter reaches the log");
	});

	private sealed class FaultLogger : Microsoft.Extensions.Logging.ILogger
	{
		private int _warnings;

		public int Warnings => Volatile.Read(ref _warnings);

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> null;

		public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

		public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (logLevel == Microsoft.Extensions.Logging.LogLevel.Warning)
				_ = Interlocked.Increment(ref _warnings);
		}
	}

	// The creation matrix.

	[TestMethod]
	public void Attach_WithNoFeatures_CreatesOnlyWhatNeedsNoProvider() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		// The marks of the word at the caret need no provider, so they have a setting of their own and are off here.
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, settings: ScriptEditorFixture.Settings with { WordHighlight = false });
		ScriptEditorSession session = view.RequireSession();

		Assert.IsNotNull(session.Navigation);
		Assert.IsNotNull(session.Formatting);
		Assert.IsNull(session.Diagnostics);
		Assert.IsNull(session.Completion);
		Assert.IsNull(session.Hover);
		Assert.IsNull(session.SignatureHelp);
		Assert.IsNull(session.CodeActions);
		Assert.IsNull(session.Links);
		Assert.IsNull(session.Rename);
		Assert.IsNull(session.Folding);
		Assert.IsNull(session.Highlights);
		Assert.IsNull(session.Selection);
		Assert.IsNull(session.Colors);
		Assert.IsNull(session.InlayHints);
		Assert.IsNull(session.CodeLenses);
		Assert.IsNull(session.InlineCompletions);
		Assert.IsNull(session.LinkedEditing);
		Assert.IsNull(session.InlineValues);
		Assert.IsNull(session.SemanticTokens);
	});

	[TestMethod]
	public void Attach_CreatesAControllerForEveryProviderThatIsAnEditorFeature() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(CreateFullFeatures(), services: s_applyingEdits, settings: new() { CodeLenses = true });
		ScriptEditorSession session = view.RequireSession();

		Assert.IsNotNull(session.Diagnostics, "diagnostics, with the tags that fade and strike through");
		Assert.IsNotNull(session.Completion);
		Assert.IsNotNull(session.Hover);
		Assert.IsNotNull(session.SignatureHelp);
		Assert.IsNotNull(session.CodeActions);
		Assert.IsNotNull(session.Links);
		Assert.IsNotNull(session.Rename);
		Assert.IsNotNull(session.Folding);
		Assert.IsNotNull(session.Highlights);
		Assert.IsNotNull(session.Selection);
		Assert.IsNotNull(session.Colors);
		Assert.IsNotNull(session.InlayHints);
		Assert.IsNotNull(session.CodeLenses);
		Assert.IsNotNull(session.InlineCompletions);
		Assert.IsNotNull(session.LinkedEditing);
		Assert.IsNotNull(session.InlineValues);
		Assert.IsTrue(session.Navigation.CanGoToDefinition);
		Assert.IsTrue(session.Navigation.CanGoToTypeDefinition);
		Assert.IsTrue(session.Navigation.CanGoToDeclaration);
		Assert.IsTrue(session.Navigation.CanGoToImplementation);
		Assert.IsTrue(session.Navigation.CanFindReferences);
		Assert.IsTrue(session.Formatting.CanFormat);
		Assert.IsTrue(session.Formatting.CanFormatSelection);
	});

	[TestMethod]
	public void Attach_WithoutAnApplyEditCallback_HasNoCodeActionsBecauseThereIsNowhereToPutTheEdit() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { CodeActions = Mock.Of<ICodeActionProvider>() });

		Assert.IsNull(view.RequireSession().CodeActions);
	});

	[TestMethod]
	public void QuickFixes_AreOfferedOnlyWhenTheLanguagePublishesDiagnostics() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView withDiagnostics = fixture.CreateView(
			new LanguageFeatures { CodeActions = Mock.Of<ICodeActionProvider>(), Diagnostics = Mock.Of<IDiagnosticsProvider>() },
			services: s_applyingEdits);
		using ScriptEditorView without = fixture.CreateView(new LanguageFeatures { CodeActions = Mock.Of<ICodeActionProvider>() }, services: s_applyingEdits);

		Assert.IsNotNull(withDiagnostics.RequireSession().CodeActions.Required().QuickFixes);
		Assert.IsNull(without.RequireSession().CodeActions.Required().QuickFixes);
	});

	[TestMethod]
	public void TheQuickFixLinkOfTheHover_OpensTheMenuAfterTheClickHasEnded_NotInsideIt() => WpfTest.Run(async () =>
	{
		// The popup closes inside the click on its link; a menu that opens in that same click is closed with the popup, so the hook posts the opening.
		Mock<ICodeActionProvider> provider = new();

		_ = provider
			.Setup(static actions => actions.GetCodeActionsAsync(It.IsAny<CodeActionRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([new CodeAction("Fix the problem", kind: "quickfix")]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { CodeActions = provider.Object, Diagnostics = Mock.Of<IDiagnosticsProvider>() }, "abc def", services: s_applyingEdits);

		fixture.Show(view);

		CodeActionFeature feature = view.RequireSession().CodeActions.Required();
		HoverQuickFixHooks? quickFixes = feature.QuickFixes;

		Assert.IsNotNull(quickFixes, "The language publishes diagnostics, so the feature offers quick fixes.");

		HoverQuickFixHooks hooks = quickFixes.Value;
		Diagnostic diagnostic = new(DiagnosticSeverity.Error, "A problem", new TextRange(0, 3));

		Assert.IsTrue(await hooks.HasQuickFixesAsync(diagnostic, CancellationToken.None), "The diagnostic has a quick fix, so the popup shows the link.");

		Assert.IsTrue(hooks.TryOpenQuickFixes(diagnostic, new Point(40.0, 20.0)));
		Assert.IsFalse(feature.IsQuickFixMenuOpen, "The menu does not open inside the click that asks for it.");

		await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

		Assert.IsTrue(feature.IsQuickFixMenuOpen, "The menu opens once the click has ended.");
	});

	[TestMethod]
	public void Hover_IsCreatedForALanguageThatOnlyPublishesDiagnostics() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Diagnostics = Mock.Of<IDiagnosticsProvider>() });

		Assert.IsNotNull(view.RequireSession().Hover);
	});

	[TestMethod]
	public void SemanticTokens_NeedAStyleResolverAndFollowItsReplacement() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { SemanticTokens = CreateTokenSource() });

		Assert.IsNull(view.RequireSession().SemanticTokens, "a theme must give the token types a style first");

		view.SemanticTokenStyles = Mock.Of<ISemanticTokenStyleResolver>();

		Assert.IsNotNull(view.RequireSession().SemanticTokens);

		view.SemanticTokenStyles = null;

		Assert.IsNull(view.RequireSession().SemanticTokens);
	});

	[TestMethod]
	public void SemanticTokenStyles_SetBeforeAttach_ColorTheFirstSession() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateDetachedView();

		view.SemanticTokenStyles = Mock.Of<ISemanticTokenStyleResolver>();
		view.Attach(fixture.Uri, new LanguageFeatures { SemanticTokens = CreateTokenSource() });

		Assert.IsNotNull(view.RequireSession().SemanticTokens);
	});

	// The settings.

	[TestMethod]
	public void InlayHints_AreNotAskedForUntilTheSettingIsOn() => WpfTest.Run(async () =>
	{
		Mock<IInlayHintProvider> provider = new();

		provider.Setup(static hints => hints.GetInlayHintsAsync(It.IsAny<InlayHintRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((IReadOnlyList<InlayHint>?)[]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { InlayHints = provider.Object }, "local x = f(1, 2)");
		fixture.Show(view);

		await WpfTest.SettleAsync();

		provider.Verify(static hints => hints.GetInlayHintsAsync(It.IsAny<InlayHintRequest>(), It.IsAny<CancellationToken>()), Times.Never);
		Assert.IsFalse(view.RequireSession().InlayHints.Required().IsEnabled);

		view.ApplySettings(new ScriptEditorSettings { InlayHints = true });
		view.Editor.Document.Insert(0, " ");

		await WpfTest.WaitUntilAsync(
			() => provider.Invocations.Any(static call => call.Method.Name == nameof(IInlayHintProvider.GetInlayHintsAsync)),
			because: "the inlay hint request after the setting is switched on");
		Assert.IsTrue(view.RequireSession().InlayHints.Required().IsEnabled);
	});

	[TestMethod]
	public void CodeLenses_SwitchedOff_AreNotAskedForUntilTheSettingIsOn() => WpfTest.Run(async () =>
	{
		Mock<ICodeLensProvider> provider = new();

		provider.Setup(static lenses => lenses.GetCodeLensesAsync(It.IsAny<CodeLensRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((IReadOnlyList<CodeLens>?)[]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { CodeLenses = provider.Object }, "local x = 1", settings: new() { CodeLenses = false });
		fixture.Show(view);

		await WpfTest.SettleAsync();

		CodeLensController controller = view.RequireSession().CodeLenses.Required();

		provider.Verify(static lenses => lenses.GetCodeLensesAsync(It.IsAny<CodeLensRequest>(), It.IsAny<CancellationToken>()), Times.Never);
		Assert.IsFalse(controller.IsEnabled, "off while the setting is off");

		view.ApplySettings(new ScriptEditorSettings { CodeLenses = true });

		Assert.IsTrue(controller.IsEnabled);
		Assert.AreSame(controller, view.RequireSession().CodeLenses, "the controller is kept, not created again");

		await WpfTest.WaitUntilAsync(
			() => provider.Invocations.Any(static call => call.Method.Name == nameof(ICodeLensProvider.GetCodeLensesAsync)),
			because: "the code lens request after the setting is switched on");

		view.ApplySettings(new ScriptEditorSettings { CodeLenses = false });

		Assert.IsFalse(controller.IsEnabled);
		Assert.AreSame(controller, view.RequireSession().CodeLenses);
	});

	[TestMethod]
	public void CodeLenses_SwitchedOnInTheStartSettings_AreCreatedWithTheSession() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(
			new LanguageFeatures { CodeLenses = Mock.Of<ICodeLensProvider>() },
			settings: new() { CodeLenses = true });

		Assert.IsTrue(view.RequireSession().CodeLenses.Required().IsEnabled);
	});

	[TestMethod]
	public void InlineCompletionsLinkedEditingAndInlineValues_AreOffByDefaultAndFollowTheSettings() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(CreateFullFeatures(), "a\nb");
		ScriptEditorSession session = view.RequireSession();

		Assert.IsFalse(session.InlineCompletions.Required().IsEnabled);
		Assert.IsFalse(session.LinkedEditing.Required().IsEnabled);
		Assert.IsNull(session.InlineValues.Required().Context);

		view.ApplySettings(new ScriptEditorSettings { InlineCompletions = true, LinkedEditing = true, InlineValues = true });

		Assert.IsTrue(session.InlineCompletions.Required().IsEnabled);
		Assert.IsTrue(session.LinkedEditing.Required().IsEnabled);
		Assert.IsNotNull(session.InlineValues.Required().Context);

		view.ApplySettings(ScriptEditorSettings.Default);

		Assert.IsFalse(session.InlineCompletions.Required().IsEnabled);
		Assert.IsNull(session.InlineValues.Required().Context);
	});

	[TestMethod]
	public void InlineValues_FollowTheCaretLineWhileOn() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(
			new LanguageFeatures { InlineValues = Mock.Of<IInlineValueProvider>() },
			"first\nsecond",
			settings: new() { InlineValues = true });

		Assert.AreEqual(0, view.RequireSession().InlineValues.Required().Context.RequiredValue().StoppedLocation.Offset);

		view.Editor.CaretOffset = 8;

		Assert.AreEqual(6, view.RequireSession().InlineValues.Required().Context.RequiredValue().StoppedLocation.Offset);
	});

	[TestMethod]
	public void DocumentColors_AreOnByDefaultAndFollowTheSetting() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { DocumentColors = Mock.Of<IDocumentColorProvider>() });

		Assert.IsTrue(view.RequireSession().Colors.Required().IsEnabled);

		view.ApplySettings(new ScriptEditorSettings { DocumentColors = false });

		Assert.IsFalse(view.RequireSession().Colors.Required().IsEnabled);
	});

	[TestMethod]
	public void ApplySettings_FollowsTheWheelZoomSetting() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures(), "x");

		Assert.IsTrue(view.Behaviors.IsWheelZoomEnabled, "on by default");

		view.ApplySettings(new ScriptEditorSettings { WheelZoom = false });

		Assert.IsFalse(view.Behaviors.IsWheelZoomEnabled);
		Assert.IsFalse(view.Settings.WheelZoom);

		// The commands zoom whatever the wheel does.
		double size = view.Editor.FontSize;

		view.Behaviors.ZoomIn();

		Assert.IsTrue(view.Editor.FontSize > size);

		view.ApplySettings(new ScriptEditorSettings());

		Assert.IsTrue(view.Behaviors.IsWheelZoomEnabled);
	});

	[TestMethod]
	public void ApplySettings_FollowsThePasteReindentSetting() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None);

		Assert.IsTrue(view.Behaviors.IsPasteReindentEnabled);

		view.ApplySettings(new ScriptEditorSettings { PasteReindent = false });

		Assert.IsFalse(view.Behaviors.IsPasteReindentEnabled);
		Assert.IsFalse(view.Settings.PasteReindent);
	});

	// The controllers at work, with fake providers.

	[TestMethod]
	public void Diagnostics_ShowWhatTheProviderAnswersAndKeepTheTagsOfTheDiagnostic() => WpfTest.Run(async () =>
	{
		Diagnostic unused = new(DiagnosticSeverity.Hint, "Unused name", new TextRange(4, 3)) { Tags = DiagnosticTags.Unnecessary };
		Diagnostic deprecated = new(DiagnosticSeverity.Warning, "Deprecated", new TextRange(10, 2)) { Tags = DiagnosticTags.Deprecated };
		Mock<IDiagnosticsProvider> provider = new();

		provider.Setup(static diagnostics => diagnostics.GetDiagnosticsAsync(It.IsAny<DiagnosticsRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([unused, deprecated]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Diagnostics = provider.Object }, "foo bar baz qux");

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Diagnostics.Required().FindAt(5) is not null, because: "the diagnostics of the provider");

		Assert.AreEqual(DiagnosticTags.Unnecessary, view.RequireSession().Diagnostics.Required().FindAt(5).Required().Tags);
		Assert.AreEqual(DiagnosticTags.Deprecated, view.RequireSession().Diagnostics.Required().FindAt(10).Required().Tags);
		Assert.IsNull(view.RequireSession().Diagnostics.Required().FindAt(0));
	});

	[TestMethod]
	public void Folding_AsksTheProviderForTheFoldsOfTheDocument() => WpfTest.Run(async () =>
	{
		Mock<IFoldingRangeProvider> provider = new();

		provider.Setup(static folds => folds.GetFoldingRangesAsync(It.IsAny<FoldingRangeRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((IReadOnlyList<FoldingRange>?)[new FoldingRange(0, 2)]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Folding = provider.Object }, "[Level]\nName=Home\nEnd=1");

		await WpfTest.WaitUntilAsync(
			() => provider.Invocations.Any(static call => call.Method.Name == nameof(IFoldingRangeProvider.GetFoldingRangesAsync)),
			because: "the folding request");
	});

	[TestMethod]
	public void DocumentHighlights_AreAskedForWhenTheCaretMoves() => WpfTest.Run(async () =>
	{
		Mock<IDocumentHighlightProvider> provider = new();

		provider.Setup(static marks => marks.GetDocumentHighlightsAsync(It.IsAny<DocumentHighlightRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { DocumentHighlights = provider.Object }, "foo bar foo");

		view.Editor.CaretOffset = 1;

		await WpfTest.WaitUntilAsync(
			() => provider.Invocations.Any(static call => call.Method.Name == nameof(IDocumentHighlightProvider.GetDocumentHighlightsAsync)),
			because: "the highlight request after the caret moved");
	});

	[TestMethod]
	public void Links_AreUnderlinedAndACtrlClickTargetOpensThroughTheApplication() => WpfTest.Run(async () =>
	{
		DocumentUri target = DocumentUri.FromLocalPath(@"C:\Scripts\includes\extra.txt");
		Mock<IDocumentLinkProvider> provider = new();

		provider.Setup(static links => links.GetDocumentLinksAsync(It.IsAny<DocumentLinkRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((IReadOnlyList<DocumentLink>?)[new DocumentLink(new TextRange(9, 9), target)]);

		List<DocumentUri> opened = [];
		ScriptEditorServices services = new()
		{
			IdentityPolicy = new(),
			OpenLinkAsync = (uri, _) =>
			{
				opened.Add(uri);

				return Task.FromResult(true);
			}
		};

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { DocumentLinks = provider.Object }, "#INCLUDE extra.txt", services);

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Links.Required().Links.Count == 1, because: "the link underline");

		view.Editor.CaretOffset = 12;

		Assert.IsTrue(await view.OpenLinkAtCaretAsync());
		CollectionAssert.AreEqual(new[] { target }, opened);

		view.Editor.CaretOffset = 2;

		Assert.IsFalse(await view.OpenLinkAtCaretAsync(), "a caret outside the link opens nothing");
		Assert.AreEqual(1, opened.Count);
	});

	[TestMethod]
	public void Links_WithoutAnOpenCallback_AreUnderlinedButOpenNothing() => WpfTest.Run(async () =>
	{
		Mock<IDocumentLinkProvider> provider = new();

		provider.Setup(static links => links.GetDocumentLinksAsync(It.IsAny<DocumentLinkRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((IReadOnlyList<DocumentLink>?)[new DocumentLink(new TextRange(9, 9), DocumentUri.FromLocalPath(@"C:\Scripts\extra.txt"))]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { DocumentLinks = provider.Object }, "#INCLUDE extra.txt");

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Links.Required().Links.Count == 1, because: "the link underline");

		view.Editor.CaretOffset = 12;

		Assert.IsFalse(await view.OpenLinkAtCaretAsync());
	});

	[TestMethod]
	public void SelectionRanges_GrowOutwardAndShrinkBack() => WpfTest.Run(async () =>
	{
		Mock<ISelectionRangeProvider> provider = new();

		// Innermost first: the word, then the call.
		provider.Setup(static ranges => ranges.GetSelectionRangesAsync(It.IsAny<SelectionRangeRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([new TextRange(4, 3), new TextRange(0, 11)]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { SelectionRanges = provider.Object }, "foo(bar, 1)");

		view.Editor.CaretOffset = 5;

		Assert.IsTrue(await view.ExpandSelectionAsync());
		Assert.AreEqual((4, 3), (view.Editor.SelectionStart, view.Editor.SelectionLength));

		Assert.IsTrue(await view.ExpandSelectionAsync());
		Assert.AreEqual((0, 11), (view.Editor.SelectionStart, view.Editor.SelectionLength));

		Assert.IsTrue(view.ShrinkSelection());
		Assert.AreEqual((4, 3), (view.Editor.SelectionStart, view.Editor.SelectionLength));
	});

	// Navigation.

	[TestMethod]
	public void GoToDefinition_MovesTheCaretToADefinitionInTheSameDocument() => WpfTest.Run(async () =>
	{
		Mock<IDefinitionProvider> provider = new();

		provider.Setup(static definitions => definitions.GetDefinitionAsync(It.IsAny<DefinitionRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new DefinitionLocation(new TextPositionRange(new TextPosition(1, 0), new TextPosition(1, 3))));

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Definitions = provider.Object }, "use foo\nfoo = 1");

		view.Editor.CaretOffset = 5;

		Assert.IsTrue(await view.GoToDefinitionAsync());
		Assert.AreEqual(8, view.Editor.CaretOffset);
	});

	[TestMethod]
	public void GoToDefinition_InAnotherDocument_GoesToTheApplicationWhichShowsIt() => WpfTest.Run(async () =>
	{
		DocumentUri other = DocumentUri.FromLocalPath(@"C:\Scripts\other.txt");
		Mock<IDefinitionProvider> provider = new();

		provider.Setup(static definitions => definitions.GetDefinitionAsync(It.IsAny<DefinitionRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new DefinitionLocation(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 3)), other));

		List<DefinitionLocation> shown = [];
		ScriptEditorServices services = new()
		{
			IdentityPolicy = new(),
			NavigateToLocationAsync = (location, _) =>
			{
				shown.Add(location);

				return Task.FromResult(true);
			}
		};

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Definitions = provider.Object }, "use foo", services);

		view.Editor.CaretOffset = 5;

		Assert.IsTrue(await view.GoToDefinitionAsync());
		Assert.AreEqual(other, shown.Single().DocumentUri);
		Assert.AreEqual(5, view.Editor.CaretOffset, "the caret of this document stays where it was");
	});

	[TestMethod]
	public void GoToTypeDefinitionDeclarationAndImplementation_EachAskTheirOwnProvider() => WpfTest.Run(async () =>
	{
		DefinitionLocation location = new(new TextPositionRange(new TextPosition(1, 0), new TextPosition(1, 3)));
		Mock<ITypeDefinitionProvider> types = new();
		Mock<IDeclarationProvider> declarations = new();
		Mock<IImplementationProvider> implementations = new();

		types.Setup(static provider => provider.GetTypeDefinitionAsync(It.IsAny<DefinitionRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(location);
		declarations.Setup(static provider => provider.GetDeclarationAsync(It.IsAny<DefinitionRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(location);
		implementations.Setup(static provider => provider.GetImplementationsAsync(It.IsAny<DefinitionRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([location]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(
			new LanguageFeatures { TypeDefinitions = types.Object, Declarations = declarations.Object, Implementations = implementations.Object },
			"use foo\nfoo = 1");

		view.Editor.CaretOffset = 5;
		Assert.IsTrue(await view.GoToTypeDefinitionAsync());
		Assert.AreEqual(8, view.Editor.CaretOffset);

		view.Editor.CaretOffset = 5;
		Assert.IsTrue(await view.GoToDeclarationAsync());
		Assert.AreEqual(8, view.Editor.CaretOffset);

		view.Editor.CaretOffset = 5;

		ImplementationResult implementation = await view.GoToImplementationAsync();

		Assert.AreEqual(1, implementation.Locations.Count);
		Assert.IsTrue(implementation.Navigated, "The only implementation is gone to, so the application has no list to show.");
	});

	[TestMethod]
	public void Navigation_WithoutProviders_DoesNothingAndReportsIt() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "use foo");

		Assert.IsFalse(await view.GoToDefinitionAsync());
		Assert.IsFalse(await view.GoToTypeDefinitionAsync());
		Assert.IsFalse(await view.GoToDeclarationAsync());
		Assert.AreEqual(0, (await view.GoToImplementationAsync()).Locations.Count);
		Assert.AreEqual(0, (await view.FindReferencesAsync()).Count);
		Assert.IsFalse(await view.ExpandSelectionAsync());
		Assert.IsFalse(view.ShrinkSelection());
		Assert.IsFalse(await view.OpenLinkAtCaretAsync());
	});

	[TestMethod]
	public void FindReferences_ReturnsWhatTheProviderFindsForTheNameAtTheCaret() => WpfTest.Run(async () =>
	{
		Mock<IReferenceProvider> provider = new();
		ReferenceLocation reference = new(fixtureUri(), new TextPositionRange(new TextPosition(0, 4), new TextPosition(0, 7)));

		provider.Setup(static references => references.GetReferencesAsync(It.IsAny<ReferenceRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([reference]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { References = provider.Object }, "use foo");

		view.Editor.CaretOffset = 5;

		IReadOnlyList<ReferenceLocation> found = await view.FindReferencesAsync();

		Assert.AreEqual(1, found.Count);
		provider.Verify(static references => references.GetReferencesAsync(
			It.Is<ReferenceRequest>(request => request.DocumentText == "use foo" && request.SymbolOffset == 5),
			It.IsAny<CancellationToken>()), Times.Once);

		static DocumentUri fixtureUri() => DocumentUri.FromLocalPath(@"C:\Scripts\script.txt");
	});

	// Rename, formatting, colors.

	[TestMethod]
	public void Rename_AsksTheProviderAtTheCaretWithTheNewName() => WpfTest.Run(async () =>
	{
		Mock<IRenameProvider> provider = new();

		provider.Setup(static rename => rename.GetRenameEditsAsync(It.IsAny<RenameRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(RenameResult.Edited(new WorkspaceEdit([])));

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Rename = provider.Object }, "use foo");

		view.Editor.CaretOffset = 5;

		await view.PrepareRenameAsync();
		RenameResult renamed = await view.GetRenameEditsAsync("bar");

		Assert.AreEqual(RenameOutcome.Edited, renamed.Outcome);
		Assert.IsNotNull(renamed.Edit);
		provider.Verify(
			static rename => rename.GetRenameEditsAsync(It.Is<RenameRequest>(request => request.NewName == "bar" && request.SymbolOffset == 5), It.IsAny<CancellationToken>()),
			Times.Once);
	});

	[TestMethod]
	public void Rename_WithoutAProvider_IsUnsupported() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "use foo");

		Assert.AreEqual(RenameOutcome.Unsupported, (await view.GetRenameEditsAsync("bar")).Outcome);
		Assert.AreEqual(RenamePreparationOutcome.Unsupported, (await view.PrepareRenameAsync()).Outcome);
	});

	[TestMethod]
	public void FormatDocument_AppliesTheEditsOfTheProviderInOneStep() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		Mock<IFormattingProvider> provider = new();

		provider.Setup(static formatter => formatter.GetFormattingEditsAsync(It.IsAny<FormattingRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([new TextEdit(new TextPositionRange(new TextPosition(0, 0), new TextPosition(0, 5)), "x = 1")]);

		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Formatting = provider.Object }, "x=1  \nb");

		Assert.AreEqual(FormattingOutcome.Applied, await view.FormatDocumentAsync());
		Assert.AreEqual("x = 1\nb", view.Editor.Text.Replace("\r\n", "\n"));
	});

	[TestMethod]
	public void FormatSelection_NeedsASelectionAndARangeFormatter() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		Mock<IRangeFormattingProvider> provider = new();

		provider.Setup(static formatter => formatter.GetRangeFormattingEditsAsync(It.IsAny<RangeFormattingRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([new TextEdit(new TextPositionRange(new TextPosition(1, 0), new TextPosition(1, 3)), "b = 2")]);

		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { RangeFormatting = provider.Object }, "a = 1\nb=2");

		Assert.AreEqual(FormattingOutcome.NothingToApply, await view.FormatSelectionAsync(), "nothing is selected");

		view.Editor.Select(6, 3);

		Assert.AreEqual(FormattingOutcome.Applied, await view.FormatSelectionAsync());
		Assert.AreEqual("a = 1\nb = 2", view.Editor.Text.Replace("\r\n", "\n"));
	});

	[TestMethod]
	public void FormatDocument_WithoutAFormatter_ChangesNothing() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "x=1");

		Assert.AreEqual(FormattingOutcome.NothingToApply, await view.FormatDocumentAsync());
		Assert.AreEqual("x=1", view.Editor.Text);
	});

	[TestMethod]
	public void ColorPresentations_AnotherObjectThanTheColorProviderStillWritesTheColorBack() => WpfTest.Run(async () =>
	{
		RgbColor red = new(1.0, 0.0, 0.0);
		Mock<IDocumentColorProvider> colors = new();
		Mock<IColorPresentationProvider> presentations = new();

		colors.Setup(static provider => provider.GetDocumentColorsAsync(It.IsAny<DocumentColorRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((IReadOnlyList<DocumentColor>?)[new DocumentColor(new TextRange(6, 7), red)]);
		presentations.Setup(static provider => provider.GetColorPresentationsAsync(It.IsAny<ColorPresentationRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([new ColorPresentation("rgb", new TextIncrementalEdit(new TextRange(6, 7), "255,0,0"))]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(
			new LanguageFeatures { DocumentColors = colors.Object, ColorPresentations = presentations.Object },
			"color #ff0000",
			new ScriptEditorServices { IdentityPolicy = new(), ApplyEditAsync = static _ => Task.FromResult(true) });

		view.Editor.CaretOffset = 8;

		await WpfTest.WaitUntilAsync(() => view.FindColorAtCaret() is not null, because: "the color the language found");

		DocumentColor color = view.FindColorAtCaret().RequiredValue();
		IReadOnlyList<ColorPresentation> offered = await view.GetColorPresentationsAsync(color);

		Assert.AreEqual("rgb", offered.Single().Label);
		Assert.IsTrue(view.ApplyColorPresentation(offered.Single()));
		Assert.AreEqual("color 255,0,0", view.Editor.Text);
	});

	// Popups, code lenses.

	[TestMethod]
	public void RequestCompletion_AsksTheProviderAtTheCaretAndShowsTheList() => WpfTest.Run(async () =>
	{
		Mock<ICompletionProvider> provider = new();

		provider.Setup(static completion => completion.GetCompletionItemsAsync(It.IsAny<CompletionRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([new CompletionItem("SoundFile"), new CompletionItem("SoundEffect")]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Completion = provider.Object }, "Sound");
		fixture.Show(view);

		view.Editor.TextArea.Focus();
		view.Editor.CaretOffset = 5;

		Assert.IsTrue(await view.RequestCompletionAsync());
		provider.Verify(
			static completion => completion.GetCompletionItemsAsync(It.Is<CompletionRequest>(request => request.DocumentText == "Sound"), It.IsAny<CancellationToken>()),
			Times.AtLeastOnce);
	});

	[TestMethod]
	public void RequestSignatureHelp_AsksTheProviderAtTheCaretAndShowsTheSignature() => WpfTest.Run(async () =>
	{
		Mock<ISignatureHelpProvider> provider = new();
		SignatureInformation signature = new("Fog=R, G, B", parameters: [new ParameterInformation("R"), new ParameterInformation("G"), new ParameterInformation("B")]);

		provider.Setup(static help => help.GetSignatureHelpAsync(It.IsAny<SignatureHelpRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new SignatureHelpInformation([signature]));

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { SignatureHelp = provider.Object }, "Fog=1,");
		fixture.Show(view);

		view.Editor.TextArea.Focus();
		view.Editor.CaretOffset = 6;

		Assert.IsTrue(await view.RequestSignatureHelpAsync());
		Assert.IsTrue(view.RequireSession().SignatureHelp.Required().IsVisible);
	});

	[TestMethod]
	public void CodeLensCommands_GoToTheApplicationFirstAndToTheProviderWhenTheApplicationDoesNotAnswer() => WpfTest.Run(async () =>
	{
		CodeActionCommand findReferences = new("References", "find.references");
		CodeActionCommand serverCommand = new("Run", "server.run");
		Mock<ICodeLensProvider> provider = new();
		Mock<ICodeActionCommandRunner> runner = provider.As<ICodeActionCommandRunner>();
		List<string> asked = [];

		runner.Setup(static commands => commands.TryRunAsync(It.IsAny<CodeActionCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

		ScriptEditorServices services = new()
		{
			IdentityPolicy = new(),
			RunCommandAsync = (command, _) =>
			{
				asked.Add(command.Name);

				return Task.FromResult(command.Name == "find.references");
			}
		};

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { CodeLenses = provider.Object }, "x", services, new ScriptEditorSettings { CodeLenses = true });

		Assert.IsTrue(await view.RequireSession().CodeLenses.Required().RunAsync(new CodeLens(new TextRange(0, 1), "2 references", findReferences)));
		runner.Verify(static commands => commands.TryRunAsync(It.IsAny<CodeActionCommand>(), It.IsAny<CancellationToken>()), Times.Never);

		Assert.IsTrue(await view.RequireSession().CodeLenses.Required().RunAsync(new CodeLens(new TextRange(0, 1), "Run", serverCommand)));
		runner.Verify(commands => commands.TryRunAsync(serverCommand, It.IsAny<CancellationToken>()), Times.Once);
		CollectionAssert.AreEqual(new[] { "find.references", "server.run" }, asked);
	});

	// Lifetime.

	[TestMethod]
	public void Attach_ASecondTime_ReplacesTheControllersForTheNewDocument() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Folding = Mock.Of<IFoldingRangeProvider>() });
		ScriptEditorSession first = view.RequireSession();
		DocumentUri renamed = DocumentUri.FromLocalPath(@"C:\Scripts\renamed.txt");

		view.Attach(renamed, new LanguageFeatures { Completion = Mock.Of<ICompletionProvider>() });

		Assert.AreNotSame(first, view.Session);
		Assert.AreEqual(renamed, view.DocumentUri);
		Assert.IsNull(view.RequireSession().Folding);
		Assert.IsNotNull(view.RequireSession().Completion);
	});

	[TestMethod]
	public void Attach_WithAnotherLanguage_TakesItsLanguageConfiguration() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ScriptEditorFixture.FakeLanguage hash = fixture.CreateLanguage("hash", """{ "comments": { "lineComment": "#" } }""");
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "x");

		Assert.AreEqual(";", view.Behaviors.Configuration.Comments.LineCommentDelimiter);

		view.Attach(fixture.Uri, LanguageFeatures.None, hash);
		view.Behaviors.ToggleLineComment();

		Assert.AreSame(hash, view.ScriptLanguage);
		Assert.AreEqual("# x", view.Editor.Text);
	});

	[TestMethod]
	public void Dispose_RemovesTheControllersAndRefusesANewAttach() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ScriptEditorView view = fixture.CreateView(CreateFullFeatures());

		view.Dispose();
		view.Dispose();

		Assert.IsNull(view.Session);
		Assert.ThrowsException<ObjectDisposedException>(() => view.Attach(fixture.Uri, LanguageFeatures.None));
	});

	[TestMethod]
	public void CommandsBeforeAttach_ReturnWhatAnEmptyLanguageReturns() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateDetachedView();

		Assert.IsNull(view.DocumentUri);
		Assert.IsFalse(await view.RequestCompletionAsync());
		Assert.IsFalse(await view.RequestSignatureHelpAsync());
		Assert.IsFalse(await view.OpenCodeActionsAsync());
		Assert.IsFalse(await view.GoToDefinitionAsync());
		Assert.AreEqual(FormattingOutcome.NothingToApply, await view.FormatDocumentAsync());
		Assert.IsNull(view.FindColorAtCaret());
		Assert.IsFalse(view.ApplyColorPresentation(new ColorPresentation("x", new TextIncrementalEdit(new TextRange(0, 0), "x"))));
	});
}
