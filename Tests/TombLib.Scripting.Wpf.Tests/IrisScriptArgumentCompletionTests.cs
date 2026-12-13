using ICSharpCode.AvalonEdit.CodeCompletion;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The values of an IrisScript argument open when a comma and a space are typed before it (F105), as in the legacy editor: the language
/// lists the space as a completion character and answers it, as the WinForms editor did, only after an operator such as the comma.
/// </summary>
[TestClass]
public class IrisScriptArgumentCompletionTests
{
	[TestMethod]
	public void TypingACommaAndASpace_AfterACommandWhoseNextArgumentHasKnownValues_OpensTheList() => WpfTest.Run(async () =>
	{
		string root = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"));
		string engine = Path.Combine(root, "Engine");
		string scripts = Path.Combine(engine, "script");

		Directory.CreateDirectory(scripts);
		File.WriteAllText(Path.Combine(engine, "Objects.h"), string.Empty);

		try
		{
			ScriptResourceLocator resources = new(AppContext.BaseDirectory);
			LanguageBinding binding = new(IrisScriptIds.Language, ".", ["*.txt"], []);
			ScriptEngineProfile profile = new(new("trng"), [binding], [], [], [], null);
			ScriptWorkspace workspace = new(root, scripts, engine, profile, resources);
			LanguageBindingContext context = LanguageBindingContext.Create(workspace, binding, new IrisScriptOptions(), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
			IrisScriptLanguage language = new();

			await using ILanguageFeatureSet set = language.CreateFeatures(context);

			const string Text = "[Level]\r\nCustomize= CUST_BACKGROUND";
			DocumentUri uri = DocumentUri.FromLocalPath(Path.Combine(scripts, "script.txt"));

			using ScriptEditorFixture fixture = new();
			using ScriptEditorView view = new("script.txt #1", language, resources);

			fixture.Show(view);
			view.Editor.Text = Text;
			view.Attach(uri, set.Features);
			view.Editor.TextArea.Focus();
			view.Editor.CaretOffset = Text.Length;

			EditorInput.Type(view.Editor, ", ");

			await WpfTest.WaitUntilAsync(() => view.RequireSession().Completion?.Presenter.PopupPresenter.IsPopupOpen == true, because: "the values of the background argument to open");
		}
		finally
		{
			try
			{
				Directory.Delete(root, true);
			}
			catch (IOException) { }
		}
	});

	[TestMethod]
	public void TheListOfTheValuesOfAnArgument_IsAlphabetical_WhenNothingIsTyped() => WpfTest.Run(async () =>
	{
		string root = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"));
		string engine = Path.Combine(root, "Engine");
		string scripts = Path.Combine(engine, "script");

		Directory.CreateDirectory(scripts);
		File.WriteAllText(Path.Combine(engine, "Objects.h"), string.Empty);

		try
		{
			ScriptResourceLocator resources = new(AppContext.BaseDirectory);
			LanguageBinding binding = new(IrisScriptIds.Language, ".", ["*.txt"], []);
			ScriptEngineProfile profile = new(new("trng"), [binding], [], [], [], null);
			ScriptWorkspace workspace = new(root, scripts, engine, profile, resources);
			LanguageBindingContext context = LanguageBindingContext.Create(workspace, binding, new IrisScriptOptions(), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
			IrisScriptLanguage language = new();

			await using ILanguageFeatureSet set = language.CreateFeatures(context);

			const string Text = "[Level]\r\nEnemy= 1, 100";
			DocumentUri uri = DocumentUri.FromLocalPath(Path.Combine(scripts, "script.txt"));

			using ScriptEditorFixture fixture = new();
			using ScriptEditorView view = new("script.txt #1", language, resources);

			fixture.Show(view);
			view.Editor.Text = Text;
			view.Attach(uri, set.Features);
			view.Editor.TextArea.Focus();
			view.Editor.CaretOffset = Text.Length;

			EditorInput.Type(view.Editor, ", ");

			await WpfTest.WaitUntilAsync(() => ReadOpenList().Count > 1, because: "the flags of the argument to be listed");

			string[] labels = [.. ReadOpenList()];

			CollectionAssert.AreEqual(labels.OrderBy(static label => label, StringComparer.OrdinalIgnoreCase).ToArray(), labels, string.Join(" ", labels));
		}
		finally
		{
			try
			{
				Directory.Delete(root, true);
			}
			catch (IOException) { }
		}
	});

	// The texts of the items of the open completion list, found in the popup that the presenter shows (the popup is a window of its own).
	private static IReadOnlyList<string> ReadOpenList()
	{
		foreach (PresentationSource source in PresentationSource.CurrentSources)
		{
			if (source.RootVisual is DependencyObject root && FindCompletionList(root) is { } list)
				return [.. list.Items.OfType<ICompletionData>().Select(static item => item.Text)];
		}

		return [];
	}

	private static ListBox? FindCompletionList(DependencyObject parent)
	{
		if (parent is ListBox listBox && AutomationProperties.GetName(listBox) == "Completions")
			return listBox;

		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
		{
			if (FindCompletionList(VisualTreeHelper.GetChild(parent, i)) is { } found)
				return found;
		}

		return null;
	}
}
