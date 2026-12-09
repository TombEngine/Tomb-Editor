using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The commands of a TRNG script in the editor of the studio (owner item F100): a command that TRNG added (NEW) has its own color, apart from
/// a command of the classic TR4 script (OLD). The colors come from the semantic tokens of the language service, which the studio feeds with the
/// documents of the editors.
/// </summary>
[TestClass]
public class IrisScriptCommandColorTests
{
	private const string ScriptText = "[Options]\r\nLoadSave= ENABLED\r\nSnow= SNOW_ALL_OUTSIDE\r\n[Level]\r\nName= First Level\r\nLevel= data\\first,1\r\nCustomize= CUST_KEEP_LARA_HP, 5\r\n";

	[TestMethod]
	public void ANewCommandOfATrngScript_HasItsOwnColor_ApartFromAnOldCommand() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static harness =>
			{
				File.WriteAllText(Path.Combine(harness.ScriptFolder, "Script.txt"), ScriptText);
				File.WriteAllText(Path.Combine(harness.ScriptFolder, "English.txt"), "[Strings]\r\nA\r\n");
			},
			gameVersion: TRVersion.Game.TRNG);

		// VS15 gave the old commands MediumAquamarine and the new ones SpringGreen.
		await studio.ShowThemeAsync("tombide.vs15");

		ScriptEditorView view = DocumentSession.GetView(studio.Services.GetRequiredService<DocumentSession>().Layout.ActiveTab)
			?? throw new AssertFailedException("The script is open in an editor.");

		await WpfTestHost.WaitUntilAsync(() => ColorAt(view, "Snow") == "#00FF7F", "the new command Snow= to take the color of the new commands (the tokens of the language service reach the editor)");

		Assert.AreEqual("#00FF7F", ColorAt(view, "Customize"), "a second new command");
		Assert.AreEqual("#66CDAA", ColorAt(view, "LoadSave"), "an old command");
		Assert.AreEqual("#66CDAA", ColorAt(view, "Name"), "a second old command");
		Assert.AreEqual("#66CDAA", ColorAt(view, "Level="), "a third old command");
	});

	private static string ColorAt(ScriptEditorView view, string piece)
	{
		int offset = view.Editor.Text.IndexOf(piece, StringComparison.Ordinal);

		if (offset < 0)
			return "missing";

		DocumentLine line = view.Editor.Document.GetLineByOffset(offset);
		int column = offset - line.Offset;

		view.Editor.UpdateLayout();

		if (view.Editor.TextArea.TextView.GetVisualLine(line.LineNumber) is not { } visualLine)
			return "none";

		foreach (VisualLineElement element in visualLine.Elements)
		{
			if (column >= element.RelativeTextOffset && column < element.RelativeTextOffset + element.DocumentLength)
				return element.TextRunProperties?.ForegroundBrush is SolidColorBrush brush ? $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}" : "none";
		}

		return "none";
	}
}
