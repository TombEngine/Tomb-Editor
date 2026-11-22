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
public class ClassicScriptLanguageFileWriterTests
{
	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Project\Script\English.txt");

	private static ClassicScriptLanguageFileWriter CreateWriter()
	{
		var lineService = new ClassicScriptLineService();
		var commandService = new ClassicScriptCommandService(lineService, new ClassicScriptMnemonicCatalogService(), new ClassicScriptSyntaxCatalogService());

		return new ClassicScriptLanguageFileWriter(commandService, lineService);
	}

	private static string Apply(string text, WorkspaceEdit? edit)
		=> WorkspaceEditText.Apply(text, edit);

	[TestMethod]
	public void AddNgString_InsertsANumberedLineAfterTheLastIndex()
	{
		const string text = "[ExtraNG]\r\n0: ExistingString";

		Assert.AreEqual("[ExtraNG]\r\n0: ExistingString\r\n1: NewString", Apply(text, CreateWriter().AddNgString(s_uri, new StringTextSnapshot(text), "NewString")));
	}

	[TestMethod]
	public void AddNgString_EmptySection_StartsAtZero()
	{
		const string text = "[ExtraNG]";

		Assert.AreEqual("[ExtraNG]\r\n0: NewString", Apply(text, CreateWriter().AddNgString(s_uri, new StringTextSnapshot(text), "NewString")));
	}

	[TestMethod]
	public void AddNgString_ContinuesAfterTheHighestNumberedLineAtTheEnd()
	{
		const string text = "[ExtraNG]\r\n0: A\r\n7: B\r\n";

		string result = Apply(text, CreateWriter().AddNgString(s_uri, new StringTextSnapshot(text), "C"));

		Assert.AreEqual("[ExtraNG]\r\n0: A\r\n7: B\r\n8: C\r\n", result);
	}

	[TestMethod]
	public void AddNgString_StringAlreadyDefinedWithAComment_ReturnsNull()
	{
		const string text = "[ExtraNG]\r\n0: NewString ; used\r\n1: Other\r\n";

		Assert.IsNull(CreateWriter().AddNgString(s_uri, new StringTextSnapshot(text), "NewString"));
	}

	// Pins the kept quirk of the editor-driven writer (the scan stops one line short of the end); phase 6 fixes it with the integration.
	[TestMethod]
	public void AddNgString_StringOnTheLastLine_IsAddedAgain()
	{
		const string text = "[ExtraNG]\r\n0: Alpha";

		Assert.AreEqual("[ExtraNG]\r\n0: Alpha\r\n1: Alpha", Apply(text, CreateWriter().AddNgString(s_uri, new StringTextSnapshot(text), "Alpha")));
	}

	[TestMethod]
	public void AddNgString_StringOnAnEarlierLine_IsNotAddedAgain()
	{
		const string text = "[ExtraNG]\r\n0: Alpha\r\n1: Beta";

		Assert.IsNull(CreateWriter().AddNgString(s_uri, new StringTextSnapshot(text), "Alpha"));
	}

	[TestMethod]
	public void AddNgString_StringWithRegexCharacters_IsMatchedLiterally()
	{
		const string text = "[ExtraNG]\r\n0: A(B)\r\n1: Other\r\n";

		Assert.IsNull(CreateWriter().AddNgString(s_uri, new StringTextSnapshot(text), "A(B)"));
	}

	[TestMethod]
	public void AddNgString_NoExtraNgSection_ReturnsNull()
		=> Assert.IsNull(CreateWriter().AddNgString(s_uri, new StringTextSnapshot("[Strings]\r\nA\r\n"), "NewString"));

	[TestMethod]
	public void AddLevelName_FreeSlot_ReplacesTheFirstSlotLine()
	{
		const string text = "[Strings]\r\nFirst\r\nEMPTY STRING SLOT 1\r\nEMPTY STRING SLOT 2\r\n\r\n[ExtraNG]\r\n0: A";

		string result = Apply(text, CreateWriter().AddLevelName(s_uri, new StringTextSnapshot(text), "Caves"));

		Assert.AreEqual("[Strings]\r\nFirst\r\nCaves\r\nEMPTY STRING SLOT 2\r\n\r\n[ExtraNG]\r\n0: A", result);
	}

	[TestMethod]
	public void AddLevelName_NoFreeSlot_FallsBackToANewNgString()
	{
		const string text = "[Strings]\r\nFirst\r\n\r\n[ExtraNG]\r\n0: A";

		string result = Apply(text, CreateWriter().AddLevelName(s_uri, new StringTextSnapshot(text), "Caves"));

		Assert.AreEqual("[Strings]\r\nFirst\r\n\r\n[ExtraNG]\r\n0: A\r\n1: Caves", result);
	}

	[TestMethod]
	public void AddLevelName_NoSlotAndNoExtraNg_ReturnsNull()
		=> Assert.IsNull(CreateWriter().AddLevelName(s_uri, new StringTextSnapshot("[Strings]\r\nFirst\r\n"), "Caves"));

	[TestMethod]
	public void RenameLanguageString_WithNgStringIndex_RenamesTheValue()
	{
		const string text = "[ExtraNG]\r\n0: MyString\r\n";

		Assert.AreEqual("[ExtraNG]\r\n0: NewString\r\n", Apply(text, CreateWriter().RenameLanguageString(s_uri, new StringTextSnapshot(text), "MyString", "NewString")));
	}

	[TestMethod]
	public void RenameLanguageString_ChangesOnlyTheTargetValueAndIsStable()
	{
		const string text = "[ExtraNG]\r\n0: MyString ; MyString comment\r\n1: OtherString\r\n";
		ClassicScriptLanguageFileWriter writer = CreateWriter();

		string once = Apply(text, writer.RenameLanguageString(s_uri, new StringTextSnapshot(text), "MyString", "NewString"));

		Assert.AreEqual("[ExtraNG]\r\n0: NewString ; MyString comment\r\n1: OtherString\r\n", once);
		Assert.IsNull(writer.RenameLanguageString(s_uri, new StringTextSnapshot(once), "MyString", "NewString"));
	}

	[TestMethod]
	public void RenameLanguageString_NoMatchingLine_ReturnsNull()
		=> Assert.IsNull(CreateWriter().RenameLanguageString(s_uri, new StringTextSnapshot("[ExtraNG]\r\n0: A\r\n"), "Missing", "B"));
}
