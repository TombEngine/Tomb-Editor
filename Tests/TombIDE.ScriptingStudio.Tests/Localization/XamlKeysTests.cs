using TestSupport;

namespace TombIDE.ScriptingStudio.Tests.Localization;

/// <summary>
/// The key check of the Toolkit over the views of the studio, which read the texts of the suite through the <c>Localize</c> extension of TombLib.WPF.
/// </summary>
[TestClass]
public class XamlKeysTests
{
	[TestMethod]
	public void EveryKeyThatAViewOfTheStudioAsksFor_Resolves()
		=> XamlLocalizationKeys.AssertAllResolve(XamlLocalizationKeys.FindKeys("TombIDE/TombIDE.ScriptingStudio"), minimumCount: 20);
}
