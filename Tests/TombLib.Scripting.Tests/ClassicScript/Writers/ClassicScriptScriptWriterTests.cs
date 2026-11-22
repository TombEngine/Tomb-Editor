using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.ClassicScript.Syntaxes;
using TombLib.Scripting.ClassicScript.Writers;
using TombLib.Scripting.Tests.Editing;

namespace TombLib.Scripting.Tests.ClassicScript.Writers;

[TestClass]
public class ClassicScriptScriptWriterTests
{
	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Project\Script\Script.txt");

	private static ClassicScriptScriptWriter CreateWriter()
	{
		var lineService = new ClassicScriptLineService();
		var mnemonicCatalogService = new ClassicScriptMnemonicCatalogService();
		var commandService = new ClassicScriptCommandService(lineService, mnemonicCatalogService, new ClassicScriptSyntaxCatalogService());
		var indexService = new ClassicScriptIndexService(commandService, lineService, mnemonicCatalogService);

		return new ClassicScriptScriptWriter(commandService, indexService, lineService);
	}

	private static string Apply(string text, WorkspaceEdit? edit)
		=> WorkspaceEditText.Apply(text, edit);

	[TestMethod]
	public void AppendLevelBlock_AddsTheBlockOnItsOwnLinesAtTheEnd()
	{
		const string text = "[Options]\r\nPlugin= 0, A, IGNORE\r\n";

		string result = Apply(text, CreateWriter().AppendLevelBlock(s_uri, new StringTextSnapshot(text), "[Level]\r\nName=Caves"));

		Assert.AreEqual(text + Environment.NewLine + "[Level]\r\nName=Caves" + Environment.NewLine, result);
	}

	[TestMethod]
	public void AppendLevelBlock_EmptyScript_StartsWithABreak()
	{
		string result = Apply(string.Empty, CreateWriter().AppendLevelBlock(s_uri, new StringTextSnapshot(string.Empty), "[Level]"));

		Assert.AreEqual(Environment.NewLine + "[Level]" + Environment.NewLine, result);
	}

	[TestMethod]
	public void AddPluginEntry_AppendsAfterTheLastLineOfTheOptionsSectionWithTheNextFreeIndex()
	{
		const string text = "[Options]\r\nPlugin= 0, SomePlugin, IGNORE";

		string result = Apply(text, CreateWriter().AddPluginEntry(s_uri, new StringTextSnapshot(text), "NewPlugin"));

		Assert.AreEqual("[Options]\r\nPlugin= 0, SomePlugin, IGNORE\r\nPlugin= 1, NewPlugin, IGNORE", result);
	}

	[TestMethod]
	public void AddPluginEntry_KeepsTheFollowingSectionIntact()
	{
		const string text = "[Options]\r\nPlugin= 0, SomePlugin, IGNORE\r\n\r\n[Level]\r\nName=A";

		string result = Apply(text, CreateWriter().AddPluginEntry(s_uri, new StringTextSnapshot(text), "NewPlugin"));

		StringAssert.Contains(result, "Plugin= 1, NewPlugin, IGNORE");
		StringAssert.EndsWith(result, "[Level]\r\nName=A");
	}

	[TestMethod]
	public void AddPluginEntry_PluginAlreadyDefined_ReturnsNull()
	{
		const string text = "[Options]\r\nPlugin= 0, SomePlugin, IGNORE";

		Assert.IsNull(CreateWriter().AddPluginEntry(s_uri, new StringTextSnapshot(text), "SomePlugin"));
	}

	[TestMethod]
	public void AddPluginEntry_NoOptionsSection_ReturnsNull()
		=> Assert.IsNull(CreateWriter().AddPluginEntry(s_uri, new StringTextSnapshot("[Level]\r\nName=A"), "NewPlugin"));

	[TestMethod]
	public void RenameLevelScript_RenamesTheNameValue()
	{
		const string text = "[Level]\r\nName=Level1\r\n";

		Assert.AreEqual("[Level]\r\nName=Level2\r\n", Apply(text, CreateWriter().RenameLevelScript(s_uri, new StringTextSnapshot(text), "Level1", "Level2")));
	}

	[TestMethod]
	public void RenameLevelScript_WithTrailingComment_PreservesTheComment()
	{
		const string text = "[Level]\r\nName=Level1 ; keep me\r\n";

		Assert.AreEqual("[Level]\r\nName=Level2 ; keep me\r\n", Apply(text, CreateWriter().RenameLevelScript(s_uri, new StringTextSnapshot(text), "Level1", "Level2")));
	}

	[TestMethod]
	public void RenameLevelScript_ChangesOnlyTheNameValueAndIsStable()
	{
		const string text = "[Level]\r\nName=Level1 ; Level1 comment\r\nAuthor=Level1\r\n";
		ClassicScriptScriptWriter writer = CreateWriter();

		string once = Apply(text, writer.RenameLevelScript(s_uri, new StringTextSnapshot(text), "Level1", "Level2"));

		Assert.AreEqual("[Level]\r\nName=Level2 ; Level1 comment\r\nAuthor=Level1\r\n", once);
		Assert.IsNull(writer.RenameLevelScript(s_uri, new StringTextSnapshot(once), "Level1", "Level2"));
	}

	[TestMethod]
	public void RenameLevelScript_NoMatchingLine_ReturnsNull()
		=> Assert.IsNull(CreateWriter().RenameLevelScript(s_uri, new StringTextSnapshot("[Level]\r\nName=Level1\r\n"), "Missing", "Level2"));

	[TestMethod]
	public void RenameLevelScript_OnlyTheFirstBlockWithTheNameChanges()
	{
		const string text = "[Level]\r\nName=Same\r\n[Level]\r\nName=Same\r\n";

		Assert.AreEqual("[Level]\r\nName=New\r\n[Level]\r\nName=Same\r\n", Apply(text, CreateWriter().RenameLevelScript(s_uri, new StringTextSnapshot(text), "Same", "New")));
	}
}
