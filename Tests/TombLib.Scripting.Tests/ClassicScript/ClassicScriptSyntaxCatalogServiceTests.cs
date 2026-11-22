using TombLib.Scripting.ClassicScript.Commands;
using TombLib.Scripting.ClassicScript.Syntaxes;

namespace TombLib.Scripting.Tests;

// The datasets are the language service's; these tests hold the TombIDE derivation of the syntax lines the regex providers parse: the
// keys, the "[Section] Command= arguments" text and the metadata read from it.
[TestClass]
public class ClassicScriptSyntaxCatalogServiceTests
{
	private readonly ClassicScriptSyntaxCatalogService _service = new();

	[TestMethod]
	public void GetCommandDefinition_UsesCaseInsensitiveLookupAndExposesParsedMetadata()
	{
		ClassicScriptSyntaxDefinition customize = _service.GetCommandDefinition("customize")
			?? throw new AssertFailedException("Customize syntax definition was not loaded.");
		ClassicScriptSyntaxDefinition legend = _service.GetCommandDefinition("Legend")
			?? throw new AssertFailedException("Legend syntax definition was not loaded.");

		Assert.AreEqual("Level", customize.ApplicableSection);
		Assert.AreEqual(2, customize.ArgumentCount);
		Assert.IsTrue(customize.HasArrayArguments);
		StringAssert.Contains(customize.SyntaxText, "Customize=");

		Assert.AreEqual("Level", legend.ApplicableSection);
		Assert.AreEqual(1, legend.ArgumentCount);
		Assert.IsFalse(legend.HasArrayArguments);
		StringAssert.Contains(legend.SyntaxText, "Legend=");
	}

	[TestMethod]
	public void CommandSyntaxValues_AreWrittenWithTheirSection()
	{
		Assert.AreEqual(
			"[Level] AddEffect= {ID}, {Effect Type (ADD_...)}, {Effect Flag (FADD_...)}, {Joint Type (JOINT_...)}, {ORIGIN_X_DISTANCE}, {ORIGIN_Y_DISTANCE}, {ORIGIN_Z_DISTANCE}, {EMIT_DURATION}, {PAUSE_DURATION}, {Extra Params (*Array*)}",
			_service.GetCommandSyntax("AddEffect"));

		Assert.AreEqual("[Level] Legend= {MESSAGE_STRING}", _service.GetCommandSyntax("Legend"));
		Assert.AreEqual("[Level] Customize= {TYPE (CUST_...)}, {Arguments (*Array*)}", _service.GetCommandSyntax("Customize"));
		Assert.AreEqual("[Level] Parameters= {TYPE (PARAM_...)}, {PARAM_LIST_ID}, {Parameters (*Array*)}", _service.GetCommandSyntax("Parameters"));
	}

	[TestMethod]
	public void DirectiveSyntax_IsWrittenWithTheSectionOfTheReferenceOrAny()
	{
		Assert.AreEqual("[Any] #DEFINE {CONSTANT_NAME} {VALUE}", _service.GetCommandSyntax("#DEFINE"));
		Assert.AreEqual("[Level] #FIRST_ID {COMMAND_NAME}={FIRST_ID}", _service.GetCommandSyntax("#FIRST_ID"));
		Assert.AreEqual("Any", _service.GetCommandDefinition("#INCLUDE")?.ApplicableSection);
	}

	[TestMethod]
	public void SectionVariationSyntaxKeys_HaveOneKeyForEachSectionOfACommand()
	{
		// Level, Cut and FMV have a syntax for each of several sections; the command service resolves the key from the section.
		Assert.AreEqual("[Level] Level= {LEVEL_PATH}, {SOUND_ID}", _service.GetCommandSyntax("LevelLevel"));
		Assert.AreEqual("[PCExtensions] Level= .TR4 ; Default value", _service.GetCommandSyntax("LevelPC"));
		Assert.AreEqual("[PSXExtensions] Level= .PSX ; Default value", _service.GetCommandSyntax("LevelPSX"));

		Assert.AreEqual("[PCExtensions] Cut= .TR4 ; Default value", _service.GetCommandSyntax("CutPC"));
		Assert.AreEqual("[PSXExtensions] Cut= .CUT ; Default value", _service.GetCommandSyntax("CutPSX"));

		Assert.AreEqual("[PCExtensions] FMV= .BIK ; Default value", _service.GetCommandSyntax("FMVPC"));
		Assert.AreEqual("[PSXExtensions] FMV= .FMV ; Default value", _service.GetCommandSyntax("FMVPSX"));
		Assert.AreEqual("[Level] FMV= NumberFmv, EnableEscape", _service.GetCommandSyntax("FMVLevel"));

		Assert.IsNull(_service.GetCommandSyntax("Level"));
	}

	[TestMethod]
	public void GetCustomizeAndParameterSyntax_ReturnTheSubcommandsOfTheTwoCommands()
	{
		Assert.AreEqual(
			"[Level] Customize= CUST_BAR, {Bar type (BAR_...)}, {Flags (FBAR_...)}, {X origin}, {Y origin}, {X size}, {Y size}, {Color1 ID}, {Color2 ID}, {Extra}",
			_service.GetCustomizeSyntax("cust_bar"));

		Assert.AreEqual(
			"[Level] Parameters= PARAM_RECT, RectId, XOrigin, YOrigin, Width, Height, ForeColor, BackColor",
			_service.GetParameterSyntax("param_rect"));

		Assert.IsNull(_service.GetCustomizeSyntax("PARAM_RECT"));
		Assert.IsNull(_service.GetParameterSyntax("CUST_BAR"));
		Assert.IsNull(_service.GetCustomizeSyntax(" "));
	}

	[TestMethod]
	public void GetCommandSyntaxDefinitions_ListTheClassicCommandsBeforeTheNewOnes()
	{
		IReadOnlyList<ClassicScriptSyntaxDefinition> definitions = _service.GetCommandSyntaxDefinitions();
		int firstNew = definitions.ToList().FindIndex(definition => definition.Key == "#DEFINE");

		Assert.AreEqual("AnimatingMIP", definitions[0].Key);
		Assert.IsTrue(firstNew > 0);
		Assert.IsTrue(definitions.Take(firstNew).All(definition => !definition.Key.StartsWith('#')));
		Assert.IsTrue(definitions.Skip(firstNew).Any(definition => definition.Key == "CryptPersonalKey"));
	}

	[TestMethod]
	public void CommandAndSyntaxCatalogs_AreConsistent()
	{
		var commandCatalog = new ClassicScriptCommandCatalogService();
		IReadOnlyList<ClassicScriptSyntaxDefinition> definitions = _service.GetCommandSyntaxDefinitions();

		Assert.AreEqual(definitions.Count, definitions.Select(definition => definition.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());

		foreach (ClassicScriptSyntaxDefinition definition in definitions)
		{
			Assert.IsFalse(string.IsNullOrWhiteSpace(definition.SyntaxText), definition.Key);
			Assert.IsTrue(
				definition.ApplicableSection.Equals("Any", StringComparison.OrdinalIgnoreCase)
				|| commandCatalog.Sections.Contains(definition.ApplicableSection, StringComparer.OrdinalIgnoreCase),
				$"Unknown section '{definition.ApplicableSection}' for '{definition.Key}'.");
			Assert.IsNotNull(_service.GetCommandDefinition(definition.Key));
		}
	}
}
