using TombLib.Scripting.IrisScript.Navigation;

namespace TombLib.Scripting.Tests;

[TestClass]
public class IrisScriptReferenceInfoServiceTests
{
	private readonly IrisScriptReferenceInfoService _service = new();

	[TestMethod]
	public void GetReferenceInfo_KnownOldCommand_ReturnsDescriptionWithoutMissingMessage()
	{
		IrisScriptReferenceInfo info = _service.GetReferenceInfo("Legend", ReferenceType.OldCommand);

		Assert.IsFalse(string.IsNullOrWhiteSpace(info.Description));
		Assert.IsNull(info.MissingDescriptionMessage);
	}

	[TestMethod]
	public void GetReferenceInfo_UnknownMnemonicConstant_ReturnsFlagMissingMessage()
	{
		IrisScriptReferenceInfo info = _service.GetReferenceInfo("unknown_flag", ReferenceType.MnemonicConstant);

		Assert.AreEqual(string.Empty, info.Description);
		Assert.AreEqual("No description found for the UNKNOWN_FLAG flag.", info.MissingDescriptionMessage);
	}

	[TestMethod]
	public void GetReferenceInfo_UnknownHexValue_ReturnsContextualMissingMessage()
	{
		IrisScriptReferenceInfo info = _service.GetReferenceInfo("$123", ReferenceType.MnemonicConstant);

		Assert.AreEqual(string.Empty, info.Description);
		Assert.AreEqual("Couldn't identify the hexadecimal value for the given context.", info.MissingDescriptionMessage);
	}
}
