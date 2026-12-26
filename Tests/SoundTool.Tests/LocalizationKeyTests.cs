using Microsoft.VisualStudio.TestTools.UnitTesting;
using TestSupport;

namespace SoundTool.Tests;

/// <summary>
/// The key check of the Toolkit over the views of SoundTool: every key that a view asks for is in the English files.
/// </summary>
[TestClass]
public class LocalizationKeyTests
{
    [TestMethod]
    public void EveryKeyThatAViewAsksFor_Resolves()
        => XamlLocalizationKeys.AssertAllResolve(XamlLocalizationKeys.FindKeys("SoundTool"), minimumCount: 20);
}
