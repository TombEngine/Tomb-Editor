using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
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
}
