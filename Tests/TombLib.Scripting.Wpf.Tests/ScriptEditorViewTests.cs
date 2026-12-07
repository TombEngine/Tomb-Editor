using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Markdown;
using System.Windows;
using System.Windows.Controls;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

[TestClass]
public class ScriptEditorViewTests
{
	[TestMethod]
	public void New_BuildsTheEditorTheDocumentViewAndTheFindBarForTheLanguage() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateDetachedView();

		Assert.IsNotNull(view.Editor);
		Assert.IsNotNull(view.FindBar);
		Assert.AreSame(fixture.Language, view.ScriptLanguage);
		Assert.AreEqual("script.txt #1", view.DocumentView.ViewId);
		Assert.IsNull(view.DocumentUri);
		Assert.IsNull(view.Session, "no feature before the view is attached");
	});

	[TestMethod]
	public void DocumentViews_OfTwoEditors_HaveTheirOwnIds() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView first = fixture.CreateDetachedView();
		using ScriptEditorView second = fixture.CreateDetachedView();

		Assert.AreNotEqual(first.DocumentView.ViewId, second.DocumentView.ViewId);
	});

	[TestMethod]
	public void Layout_PutsTheBreadcrumbsAboveTheEditorTheFindBarOverItAndTheOverviewRulerBesideIt() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateDetachedView();

		Grid layout = (Grid)view.Content;

		CollectionAssert.AreEqual(new UIElement[] { view.Breadcrumbs, view.Editor, view.FindBar, view.Overview }, layout.Children.Cast<UIElement>().ToArray());
		Assert.AreEqual(HorizontalAlignment.Right, view.FindBar.HorizontalAlignment);
	});

	[TestMethod]
	public void FindBar_OpensClosedAndWithTheReplaceRow() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "find me");

		Assert.IsFalse(view.FindBar.IsOpen);

		view.OpenFindBar();

		Assert.IsTrue(view.FindBar.IsOpen);
		Assert.IsFalse(view.FindBar.IsReplaceVisible);

		view.FindBar.Close();
		view.OpenFindBar(showReplace: true);

		Assert.IsTrue(view.FindBar.IsOpen);
		Assert.IsTrue(view.FindBar.IsReplaceVisible);
	});

	[TestMethod]
	public void MarkdownTheme_IsTheDefaultUntilTheApplicationSetsOne() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateDetachedView();

		Assert.AreSame(MarkdownRenderTheme.Default, view.MarkdownTheme);

		MarkdownRenderTheme dark = MarkdownRenderTheme.Default with { BodyFontSize = 12.0 };

		view.MarkdownTheme = dark;

		Assert.AreSame(dark, view.MarkdownTheme);
	});

	[TestMethod]
	public void ALanguageWhoseConfigurationIsMissing_StillEditsAndTheReasonIsLoggedAsAWarning() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ListLogger logger = new();
		ScriptEditorFixture.FakeLanguage missing = new("missing");

		using ScriptEditorView view = new("missing #1", missing, fixture.Resources, new ScriptEditorServices { IdentityPolicy = new(), Logger = logger });

		Assert.AreEqual(default, view.Behaviors.Configuration.Comments);
		Assert.AreEqual(2, logger.Warnings.Count, "the configuration and the grammar are both missing");
		StringAssert.Contains(logger.Warnings[0], "does not exist");
		StringAssert.Contains(logger.Warnings[0], "missing");
		StringAssert.Contains(logger.Warnings[1], "TextMate grammar");
	});

	[TestMethod]
	public void ALanguageWhoseConfigurationIsInvalid_StillEditsAndTheReasonIsLoggedAsAWarning() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ListLogger logger = new();
		ScriptEditorFixture.FakeLanguage broken = fixture.CreateLanguage("broken", "{ not json");

		using ScriptEditorView view = new("broken #1", broken, fixture.Resources, new ScriptEditorServices { IdentityPolicy = new(), Logger = logger });

		Assert.AreEqual(1, logger.Warnings.Count);
		StringAssert.Contains(logger.Warnings[0], "not valid");
	});

	[TestMethod]
	public void ALanguageWithAValidConfiguration_LogsNothing() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ListLogger logger = new();

		using ScriptEditorView view = fixture.CreateDetachedView(new ScriptEditorServices { IdentityPolicy = new(), Logger = logger });

		Assert.AreEqual(0, logger.Warnings.Count);
		Assert.AreEqual(";", view.Behaviors.Configuration.Comments.LineCommentDelimiter);
	});

	[TestMethod]
	public void StartSettings_ReachTheEditingBehavioursAndTheSession() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ScriptEditorSettings settings = new() { PasteReindent = false, InlayHints = true };

		using ScriptEditorView view = fixture.CreateDetachedView(settings: settings);

		Assert.IsFalse(view.Behaviors.IsPasteReindentEnabled);
		Assert.AreSame(settings, view.Settings);
	});

	[TestMethod]
	public void Labels_AreEnglishUntilTheApplicationFillsThemFromItsLocalization()
	{
		Assert.AreEqual("Quick Fix...", new ScriptEditorLabels().QuickFix);
		Assert.AreEqual("Nach Korrektur", new ScriptEditorLabels { QuickFix = "Nach Korrektur" }.QuickFix);
	}

	[TestMethod]
	public void Settings_AreOffByDefaultForTheFeaturesThatDrawBetweenTheText_ExceptCodeLenses()
	{
		ScriptEditorSettings settings = ScriptEditorSettings.Default;

		Assert.IsFalse(settings.InlayHints);
		Assert.IsTrue(settings.CodeLenses);
		Assert.IsFalse(settings.InlineCompletions);
		Assert.IsFalse(settings.LinkedEditing);
		Assert.IsFalse(settings.InlineValues);
		Assert.IsTrue(settings.DocumentColors);
		Assert.IsTrue(settings.PasteReindent);
		Assert.IsNull(settings.HoverDelay);
	}

	private sealed class ListLogger : ILogger
	{
		public List<string> Warnings { get; } = [];

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> null;

		public bool IsEnabled(LogLevel logLevel)
			=> true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (logLevel == LogLevel.Warning)
				Warnings.Add(formatter(state, exception));
		}
	}
}
