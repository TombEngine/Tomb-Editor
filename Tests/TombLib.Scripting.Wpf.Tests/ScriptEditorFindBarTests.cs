using Nickelony.CodeKit.Editor.FindReplace;
using System.Windows.Input;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The find bar of the editor host over a real editor: search, step through the matches and wrap, the options, replace and its
/// single undo step, and the ways the bar opens.
/// </summary>
[TestClass]
public class ScriptEditorFindBarTests
{
	private const string Text = "foo bar Foo baz foo\nfoobar FOO";

	private static ScriptEditorView CreateOpenView(ScriptEditorFixture fixture, FindQuery query, string text = Text, bool showReplace = false)
	{
		ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, text);

		fixture.Show(view);
		view.OpenFindBar(showReplace);
		view.FindBar.Query = query;

		return view;
	}

	private static async Task WaitForMatchesAsync(ScriptEditorView view, int count)
		=> await WpfTest.WaitUntilAsync(() => view.FindBar.Controller.Matches.Count == count, because: $"{count} matches");

	private static (int Start, int Length) Selection(ScriptEditorView view)
		=> (view.Editor.SelectionStart, view.Editor.SelectionLength);

	[TestMethod]
	public void FindNext_SelectsTheMatchesInOrderAndWrapsAround() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateOpenView(fixture, new FindQuery("foo"));

		await WaitForMatchesAsync(view, 5);

		// The default is a search that ignores case and finds the part of a word; the first match that is found is the next one after the caret.
		view.Editor.CaretOffset = 0;

		(int Start, int Length)[] visited = new (int, int)[6];

		for (int i = 0; i < visited.Length; i++)
		{
			Assert.IsTrue(view.FindBar.FindNext());

			visited[i] = Selection(view);
		}

		CollectionAssert.AreEqual(new[] { (8, 3), (16, 3), (20, 3), (27, 3), (0, 3), (8, 3) }, visited, string.Join(" ", visited) + ": every match after the caret in turn, then the first again");
	});

	[TestMethod]
	public void FindPrevious_StepsBackAndWraps() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateOpenView(fixture, new FindQuery("foo"));

		await WaitForMatchesAsync(view, 5);

		view.Editor.CaretOffset = 0;

		Assert.IsTrue(view.FindBar.FindPrevious());
		Assert.AreEqual((27, 3), Selection(view), "before the first match is the last");

		Assert.IsTrue(view.FindBar.FindPrevious());
		Assert.AreEqual((20, 3), Selection(view));
	});

	[TestMethod]
	public void Query_Options_NarrowTheMatches() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateOpenView(fixture, new FindQuery("foo", MatchCase: true));

		await WaitForMatchesAsync(view, 3);

		view.FindBar.Query = new FindQuery("foo", MatchWholeWord: true);

		await WaitForMatchesAsync(view, 4);

		view.FindBar.Query = new FindQuery(@"fo+\b", UseRegex: true);

		await WaitForMatchesAsync(view, 4);

		view.FindBar.Query = new FindQuery("nothing here");

		await WaitForMatchesAsync(view, 0);

		Assert.IsFalse(view.FindBar.FindNext(), "no match, nothing to select");
	});

	[TestMethod]
	public void Query_AnInvalidRegex_IsAProblemOfTheBarAndMatchesNothing() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateOpenView(fixture, new FindQuery("(unclosed", UseRegex: true));

		await WpfTest.WaitUntilAsync(() => view.FindBar.HasProblem, because: "the bar to report the broken pattern");

		Assert.AreEqual(0, view.FindBar.Controller.Matches.Count);

		view.FindBar.Query = new FindQuery("foo");

		await WpfTest.WaitUntilAsync(() => !view.FindBar.HasProblem, because: "the problem to clear");
	});

	[TestMethod]
	public void ReplaceCurrent_ReplacesTheSelectedMatchAndMovesToTheNext() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateOpenView(fixture, new FindQuery("foo", MatchCase: true), "foo bar foo", showReplace: true);

		view.FindBar.ReplaceText = "qux";

		await WaitForMatchesAsync(view, 2);

		view.Editor.CaretOffset = 0;

		Assert.IsTrue(view.FindBar.FindNext());
		Assert.AreEqual((8, 3), Selection(view));
		Assert.IsTrue(view.FindBar.ReplaceCurrent());
		Assert.AreEqual("foo bar qux", view.Editor.Text);

		await WaitForMatchesAsync(view, 1);

		Assert.IsTrue(view.FindBar.FindNext());
		Assert.IsTrue(view.FindBar.ReplaceCurrent());
		Assert.AreEqual("qux bar qux", view.Editor.Text);
	});

	[TestMethod]
	public void ReplaceAll_ReplacesEveryMatchAndOneUndoBringsThemAllBack() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateOpenView(fixture, new FindQuery("foo", MatchCase: true), "foo bar foo\nfoo", showReplace: true);

		view.FindBar.ReplaceText = "qux";

		await WaitForMatchesAsync(view, 3);

		Assert.AreEqual(3, view.FindBar.ReplaceAll());
		Assert.AreEqual("qux bar qux\nqux", view.Editor.Text);

		view.Editor.Undo();

		Assert.AreEqual("foo bar foo\nfoo", view.Editor.Text, "the whole replacement is one step");
	});

	[TestMethod]
	public void Close_HidesTheBarAndKeepsTheText() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateOpenView(fixture, new FindQuery("foo"));

		await WaitForMatchesAsync(view, 5);

		view.FindBar.Close();

		Assert.IsFalse(view.FindBar.IsOpen);
		Assert.AreEqual(Text, view.Editor.Text);
	});

	[TestMethod]
	public void EditorKeys_F3StepsThroughTheMatchesAndEscapeClosesTheBar() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateOpenView(fixture, new FindQuery("foo", MatchCase: true));

		view.Editor.TextArea.Focus();

		await WaitForMatchesAsync(view, 3);

		view.Editor.CaretOffset = 0;

		Assert.IsTrue(view.FindBar.HandlesEditorKeys, "the bar routes Ctrl+F, Ctrl+H and F3 until the application owns them");
		Assert.IsTrue(EditorInput.Press(view.Editor, Key.F3));
		Assert.AreEqual((16, 3), Selection(view));

		view.FindBar.HandlesEditorKeys = false;

		Assert.IsFalse(EditorInput.Press(view.Editor, Key.F3), "the application owns the key now");
		Assert.AreEqual((16, 3), Selection(view));

		Assert.IsTrue(EditorInput.Press(view.Editor, Key.Escape), "Escape closes the bar whoever owns the keys");
		Assert.IsFalse(view.FindBar.IsOpen);
	});
}
