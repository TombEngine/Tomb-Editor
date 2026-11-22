using TombLib.Scripting.ClassicScript.Descriptions;

namespace TombLib.Scripting.Tests;

// The help texts are the language service's (the commands and OCBs of its datasets, the constants of scripter_constants.txt); these
// tests hold how the TombIDE lookups find them.
[TestClass]
public class ClassicScriptDescriptionCatalogServiceTests
{
	private readonly ClassicScriptDescriptionCatalogService _service = new();

	[TestMethod]
	public void GetNewCommandDescription_KnownCommand_ReturnsFullDescription()
	{
		string description = _service.GetNewCommandDescription("AddEffect");

		Assert.IsFalse(string.IsNullOrEmpty(description));
		StringAssert.Contains(description, "Syntax: AddEffect=");
	}

	[TestMethod]
	public void GetNewCommandDescription_DirectiveAndNewCommandWithAnEquals_AreFound()
	{
		StringAssert.Contains(_service.GetNewCommandDescription("#DEFINE"), "Syntax: #DEFINE");
		StringAssert.Contains(_service.GetNewCommandDescription("AddEffect="), "Syntax: AddEffect=");
	}

	[TestMethod]
	public void GetNewCommandDescription_ClassicCommand_IsNotANewCommand()
	{
		Assert.AreEqual(string.Empty, _service.GetNewCommandDescription("Legend"));
		Assert.AreEqual(string.Empty, _service.GetOldCommandDescription("AddEffect"));
	}

	[TestMethod]
	public void GetOldCommandDescription_KnownCommand_ReturnsDescription()
	{
		string description = _service.GetOldCommandDescription("Legend");

		Assert.IsFalse(string.IsNullOrEmpty(description));
		StringAssert.Contains(description, "Syntax: Legend=");
	}

	[TestMethod]
	public void GetOldCommandDescription_SectionAndTopic_AreFound()
	{
		StringAssert.Contains(_service.GetOldCommandDescription("[Level]"), "Level section");
		StringAssert.Contains(_service.GetOldCommandDescription("Unknown"), "list of unknown script commands");
	}

	[TestMethod]
	public void GetMnemonicConstantDescription_KnownConstant_ReturnsTheRemarkOfTheConstantsFile()
	{
		string description = _service.GetMnemonicConstantDescription("ADD_BLOOD");

		Assert.IsFalse(string.IsNullOrEmpty(description));
		StringAssert.Contains(description, "blood", StringComparison.OrdinalIgnoreCase);
	}

	[TestMethod]
	public void GetOcbDescription_KnownOcb_ReturnsDescription()
	{
		string description = _service.GetOcbDescription("NEW_Kayak");

		Assert.IsFalse(string.IsNullOrEmpty(description));
		StringAssert.Contains(description, "OCB 1 = Add a mist wake");
	}

	[TestMethod]
	public void GetOcbDescription_NameOfTheEntry_IsFoundAsWritten()
	{
		Assert.AreEqual(_service.GetOcbDescription("NEW_Kayak"), _service.GetOcbDescription("_NEW Kayak"));
	}

	[TestMethod]
	public void GetDescription_IsCaseInsensitive()
	{
		string lower = _service.GetNewCommandDescription("addeffect");
		string upper = _service.GetNewCommandDescription("ADDEFFECT");

		Assert.AreEqual(upper, lower);
		Assert.IsFalse(string.IsNullOrEmpty(lower));
	}

	[TestMethod]
	public void GetDescription_AppliesTheKeyNormalizationOfTheArchive()
	{
		// Space to underscore, as the archive reader did when building info_<keyword>.txt, and leading underscores trimmed.
		string underscored = _service.GetMnemonicConstantDescription("ADD_BLOOD");

		Assert.IsFalse(string.IsNullOrEmpty(underscored));
		Assert.AreEqual(underscored, _service.GetMnemonicConstantDescription("ADD BLOOD"));
		Assert.AreEqual(underscored, _service.GetMnemonicConstantDescription("_ADD_BLOOD"));
	}

	[TestMethod]
	public void GetDescription_MissingKey_ReturnsEmptyString()
	{
		Assert.AreEqual(string.Empty, _service.GetNewCommandDescription("definitely_not_a_real_command"));
		Assert.AreEqual(string.Empty, _service.GetMnemonicConstantDescription("NOT_A_REAL_CONSTANT"));
		Assert.AreEqual(string.Empty, _service.GetOcbDescription("NOT_A_REAL_OCB"));
	}

	[TestMethod]
	public void GetMnemonicConstantDescription_NonAsciiRemark_KeepsItsCharacters()
	{
		// The constants file is Windows-1252 text, which the language service decodes as such; the old Markdown copy showed U+FFFD.
		string description = _service.GetMnemonicConstantDescription("EDGX_RECORDING_DEMO");

		Assert.IsFalse(string.IsNullOrEmpty(description));
		Assert.IsFalse(description.Contains('�'));
	}
}
