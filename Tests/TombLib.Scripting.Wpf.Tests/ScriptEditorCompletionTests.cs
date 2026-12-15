using Moq;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using System.Windows.Input;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// Typing into the editor and what the completion popup does with it: the words that ask the provider, the scopes that ask
/// nothing, the accepted item that replaces the typed word, and the characters the provider names as triggers.
/// </summary>
[TestClass]
public class ScriptEditorCompletionTests
{
	private static Mock<ICompletionProvider> CreateProvider(params string[] labels)
	{
		Mock<ICompletionProvider> provider = new();

		provider.Setup(static completion => completion.GetCompletionItemsAsync(It.IsAny<CompletionRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([.. labels.Select(static label => new CompletionItem(label))]);

		return provider;
	}

	private static int CountRequests(Mock<ICompletionProvider> provider)
		=> provider.Invocations.Count(static call => call.Method.Name == nameof(ICompletionProvider.GetCompletionItemsAsync));

	private static bool IsListOpen(ScriptEditorView view)
		=> view.RequireSession().Completion.Required().Presenter.PopupPresenter.IsPopupOpen;

	private static ScriptEditorView CreateShownView(ScriptEditorFixture fixture, LanguageFeatures features, string text = "")
	{
		ScriptEditorView view = fixture.CreateView(features, text);

		fixture.Show(view);
		view.Editor.TextArea.Focus();
		view.Editor.CaretOffset = text.Length;

		return view;
	}

	// The list selects its best match a moment after it opens (the engine does it when the dispatcher is idle), and Tab accepts the
	// selection or, when there is none yet, only closes the list, so the test lets the dispatcher run before it presses the key.
	private static async Task AcceptAsync(ScriptEditorView view)
	{
		await WpfTest.IdleAsync(5);

		Assert.IsTrue(EditorInput.Press(view.Editor, Key.Tab), "the list takes the key");
		Assert.IsFalse(IsListOpen(view));
	}
	[TestMethod]
	public void Typing_AWord_AsksTheProviderAtTheCaretAndShowsTheList() => WpfTest.Run(async () =>
	{
		Mock<ICompletionProvider> provider = CreateProvider("SoundFile", "SoundEffect", "Fog");

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Completion = provider.Object });

		EditorInput.Type(view.Editor, "Sou");

		await WpfTest.WaitUntilAsync(() => IsListOpen(view), because: "the completion list of the typed word");

		provider.Verify(
			static completion => completion.GetCompletionItemsAsync(It.Is<CompletionRequest>(request => request.DocumentText.StartsWith("Sou") && request.CaretOffset >= 1), It.IsAny<CancellationToken>()),
			Times.AtLeastOnce);
	});

	[TestMethod]
	public void Typing_InACommentOrADigit_AsksNothing() => WpfTest.Run(async () =>
	{
		Mock<ICompletionProvider> provider = CreateProvider("SoundFile");

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Completion = provider.Object }, "; ");

		// The fake language comments with a semicolon, so the scope of the caret is a comment.
		EditorInput.Type(view.Editor, "Sou");

		view.Editor.Text = string.Empty;
		EditorInput.Type(view.Editor, "12");

		// The requests are debounced, in the order they were asked for, so a request that is not made for the comment and the number
		// is shown by one that is made after them: a word that is completed is the control that comes last.
		view.Editor.Text = string.Empty;
		EditorInput.Type(view.Editor, "Fo");

		await WpfTest.WaitUntilAsync(() => CountRequests(provider) > 0, because: "the control word to be asked");
		await WpfTest.IdleAsync(5);

		Assert.IsTrue(
			provider.Invocations.Where(static call => call.Method.Name == nameof(ICompletionProvider.GetCompletionItemsAsync)).All(static call => ((CompletionRequest)call.Arguments[0]).DocumentText.StartsWith("Fo", StringComparison.Ordinal)),
			"a comment and a number are not completed: only the word of the control was asked");
	});

	[TestMethod]
	public void Accepting_AnItem_ReplacesTheTypedWordAndClosesTheList() => WpfTest.Run(async () =>
	{
		Mock<ICompletionProvider> provider = CreateProvider("SoundFile", "SoundEffect");

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Completion = provider.Object });

		EditorInput.Type(view.Editor, "Soun");

		await WpfTest.WaitUntilAsync(() => IsListOpen(view), because: "the completion list");

		await AcceptAsync(view);

		Assert.AreEqual("SoundFile", view.Editor.Text);
		Assert.IsFalse(IsListOpen(view));
		Assert.AreEqual(9, view.Editor.CaretOffset);
	});

	[TestMethod]
	public void Escape_ClosesTheListAndKeepsTheTypedWord() => WpfTest.Run(async () =>
	{
		Mock<ICompletionProvider> provider = CreateProvider("SoundFile");

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Completion = provider.Object });

		EditorInput.Type(view.Editor, "Sou");

		await WpfTest.WaitUntilAsync(() => IsListOpen(view), because: "the completion list");

		Assert.IsTrue(EditorInput.Press(view.Editor, Key.Escape));
		Assert.IsFalse(IsListOpen(view));
		Assert.AreEqual("Sou", view.Editor.Text);
	});

	[TestMethod]
	public void Typing_ACharacterTheProviderNamesAsATrigger_AsksWithThatTrigger() => WpfTest.Run(async () =>
	{
		Mock<ICompletionProvider> provider = CreateProvider("Setting");
		Mock<ICompletionTriggerCharacters> triggers = provider.As<ICompletionTriggerCharacters>();

		triggers.SetupGet(static source => source.TriggerCharacters).Returns(['.']);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { Completion = provider.Object });

		EditorInput.Type(view.Editor, "Flow.");

		await WpfTest.WaitUntilAsync(
			() => provider.Invocations.Any(static call => call.Method.Name == nameof(ICompletionProvider.GetCompletionItemsAsync)
				&& call.Arguments[0] is CompletionRequest { Context.TriggerCharacter: '.' }),
			because: "a request that names the trigger character");
	});
}
