using System.IO;
using TombLib.Scripting.Wpf.Editing;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The indentation of an editor (owner feedback 2, Q2): the seed from the <c>.editorconfig</c>, the text and the settings, the choice of the user, the conversions that
/// spare the lines of a string, and the way a new default reaches a document.
/// </summary>
[TestClass]
public class ScriptIndentationTests
{
	private static ScriptEditorView CreateView(ScriptEditorFixture fixture, string text, ScriptEditorSettings? settings = null)
		=> fixture.CreateView(new TombLib.Scripting.Languages.LanguageFeatures(), text, settings: settings);

	[TestMethod]
	public void AnEditorWithNoSeed_IndentsWithTabsOfFourColumns_AsTheOldEditorsDid() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, "text");

		Assert.IsFalse(view.Indentation.InsertSpaces);
		Assert.AreEqual(4, view.Indentation.Size);
		Assert.AreEqual(ScriptIndentationSource.Default, view.Indentation.Source);
	});

	[TestMethod]
	public void Seeding_ReadsTheStyleAndTheSizeFromTheText() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, "a\n  b\n    c\n  d\n    e\n");

		view.Indentation.Seed(null, ScriptEditorSettings.Default);

		Assert.IsTrue(view.Indentation.InsertSpaces);
		Assert.AreEqual(2, view.Indentation.Size);
		Assert.AreEqual(ScriptIndentationSource.Detected, view.Indentation.Source);
		Assert.IsTrue(view.Indentation.Detection!.Value.SizeDetected);
	});

	[TestMethod]
	public void Seeding_TakesTheSettingsForWhatTheTextDoesNotShow() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, "one\ntwo\n");

		view.Indentation.Seed(null, ScriptEditorSettings.Default with { InsertSpaces = true, TabSize = 3 });

		Assert.IsTrue(view.Indentation.InsertSpaces);
		Assert.AreEqual(3, view.Indentation.Size);
		Assert.AreEqual(ScriptIndentationSource.Default, view.Indentation.Source);
	});

	[TestMethod]
	public void Seeding_WithDetectionOff_TakesTheSettingsWhateverTheTextShows() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, "a\n  b\n    c\n  d\n");

		view.Indentation.Seed(null, ScriptEditorSettings.Default with { DetectIndentation = false, TabSize = 5 });

		Assert.IsFalse(view.Indentation.InsertSpaces);
		Assert.AreEqual(5, view.Indentation.Size);
		Assert.IsNull(view.Indentation.Detection);
	});

	[TestMethod]
	public void Seeding_LetsTheEditorConfigOfTheFileWin() => WpfTest.Run(() =>
	{
		string folder = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"));

		Directory.CreateDirectory(folder);

		try
		{
			File.WriteAllText(Path.Combine(folder, ".editorconfig"), "root = true\n[*.lua]\nindent_style = space\nindent_size = 3\n");

			using ScriptEditorFixture fixture = new();
			using ScriptEditorView view = CreateView(fixture, "a\n\tb\n\t\tc\n\td\n");

			view.Indentation.Seed(Path.Combine(folder, "level.lua"), ScriptEditorSettings.Default);

			Assert.IsTrue(view.Indentation.InsertSpaces, "The .editorconfig says spaces although the text shows tabs.");
			Assert.AreEqual(3, view.Indentation.Size);
			Assert.AreEqual(ScriptIndentationSource.EditorConfig, view.Indentation.Source);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	});

	[TestMethod]
	[DataRow("indent_style = tab\nindent_size = 2\ntab_width = 6", false, 6, "A file that indents with tabs gets the width of a tab from tab_width.")]
	[DataRow("indent_style = tab\nindent_size = 2", false, 2, "Without tab_width the tab is as wide as indent_size says.")]
	[DataRow("indent_style = tab\ntab_width = 6", false, 6, "tab_width alone gives the width.")]
	[DataRow("indent_style = space\nindent_size = 2\ntab_width = 6", true, 2, "For spaces a level is indent_size columns, and tab_width is the width of a tab in the text.")]
	[DataRow("indent_style = space\ntab_width = 6", true, 6, "Without indent_size the spaces follow tab_width.")]
	public void Seeding_TakesTheWidthOfATabFromTabWidthForTabs_AndTheSizeFromIndentSizeForSpaces(string settings, bool expectedSpaces, int expectedSize, string message) => WpfTest.Run(() =>
	{
		string folder = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"));

		Directory.CreateDirectory(folder);

		try
		{
			File.WriteAllText(Path.Combine(folder, ".editorconfig"), "root = true\n[*.lua]\n" + settings + "\n");

			using ScriptEditorFixture fixture = new();
			using ScriptEditorView view = CreateView(fixture, "text");

			view.Indentation.Seed(Path.Combine(folder, "level.lua"), ScriptEditorSettings.Default);

			Assert.AreEqual(expectedSpaces, view.Indentation.InsertSpaces, message);
			Assert.AreEqual(expectedSize, view.Indentation.Size, message);
			Assert.AreEqual(expectedSize, view.Editor.Options.IndentationSize, "The editor draws a tab as wide as the size says.");
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	});

	[TestMethod]
	public void AChoice_IsKept_AndRaisesTheChange() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, "text");

		int changes = 0;

		view.Indentation.Changed += (_, _) => changes++;

		view.Indentation.Use(insertSpaces: true, size: 6);

		Assert.IsTrue(view.Editor.Options.ConvertTabsToSpaces);
		Assert.AreEqual(6, view.Editor.Options.IndentationSize, "The width of a tab and the Tab key read the same two values.");
		Assert.AreEqual(ScriptIndentationSource.Chosen, view.Indentation.Source);
		Assert.AreEqual(1, changes);

		view.Indentation.Use(insertSpaces: false, size: 99);

		Assert.AreEqual(ScriptIndentation.MaxSize, view.Indentation.Size, "A size outside 1 to 8 is brought into the range.");
	});

	[TestMethod]
	public void Detecting_OnRequest_ReplacesAChoice() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, "a\n\tb\n\t\tc\n\td\n");

		view.Indentation.Use(insertSpaces: true, size: 8);
		_ = view.Indentation.Detect(defaultInsertSpaces: true, defaultSize: 4);

		Assert.IsFalse(view.Indentation.InsertSpaces);
		Assert.AreEqual(ScriptIndentationSource.Detected, view.Indentation.Source);
	});

	[TestMethod]
	public void ConvertingToSpaces_ChangesTheLeadingTabs_InOneUndoStep() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, "a\n\tb\n\t\tc\n");

		view.Indentation.Use(insertSpaces: false, size: 4);

		Assert.IsTrue(view.Indentation.ConvertToSpaces());
		Assert.AreEqual("a\n    b\n        c\n", view.Editor.Text);
		Assert.IsTrue(view.Indentation.InsertSpaces);
		Assert.AreEqual(ScriptIndentationSource.Chosen, view.Indentation.Source);

		view.Editor.Undo();

		Assert.AreEqual("a\n\tb\n\t\tc\n", view.Editor.Text, "One undo takes the whole conversion back.");
	});

	[TestMethod]
	public void ConvertingToTabs_ChangesTheLeadingGroupsOfSpaces() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, "a\n    b\n        c\n");

		view.Indentation.Use(insertSpaces: true, size: 4);

		Assert.IsTrue(view.Indentation.ConvertToTabs());
		Assert.AreEqual("a\n\tb\n\t\tc\n", view.Editor.Text);
		Assert.IsFalse(view.Indentation.InsertSpaces);
	});

	[TestMethod]
	public void ConvertingAText_ThatIsAlreadyConverted_ChangesNothingButStillMakesTheChoice() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, "a\n    b\n");

		Assert.IsFalse(view.Indentation.ConvertToSpaces());
		Assert.AreEqual("a\n    b\n", view.Editor.Text);
		Assert.IsTrue(view.Indentation.InsertSpaces);
	});

	[TestMethod]
	public void AnotherEditorOfTheDocument_FollowsTheIndentation() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView first = CreateView(fixture, "text");
		using ScriptEditorView second = CreateView(fixture, "text");

		first.Indentation.Use(insertSpaces: true, size: 2);
		second.Indentation.Follow(first.Indentation);

		Assert.IsTrue(second.Indentation.InsertSpaces);
		Assert.AreEqual(2, second.Indentation.Size);
		Assert.AreEqual(ScriptIndentationSource.Chosen, second.Indentation.Source);
	});

	[TestMethod]
	public void ANewDefault_ReachesAnEditorTheUserDidNotChoose_AndNotOneThatChose() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView untouched = CreateView(fixture, "one\ntwo\n");
		using ScriptEditorView chosen = CreateView(fixture, "one\ntwo\n");

		chosen.Indentation.Use(insertSpaces: false, size: 8);

		ScriptEditorSettings changed = ScriptEditorSettings.Default with { InsertSpaces = true, TabSize = 2 };

		untouched.ApplySettings(changed);
		chosen.ApplySettings(changed);

		Assert.IsTrue(untouched.Indentation.InsertSpaces);
		Assert.AreEqual(2, untouched.Indentation.Size);
		Assert.IsFalse(chosen.Indentation.InsertSpaces, "A choice of the user stays.");
		Assert.AreEqual(8, chosen.Indentation.Size);
	});

	[TestMethod]
	public void TheDefaults_AreTabsOfFour_WithDetectionOn()
	{
		ScriptEditorSettings settings = ScriptEditorSettings.Default;

		Assert.IsFalse(settings.InsertSpaces);
		Assert.AreEqual(4, settings.TabSize);
		Assert.IsTrue(settings.DetectIndentation);
	}
}
