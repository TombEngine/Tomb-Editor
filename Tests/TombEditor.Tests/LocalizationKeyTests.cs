using Microsoft.VisualStudio.TestTools.UnitTesting;
using TestSupport;

namespace TombEditor.Tests;

/// <summary>
/// The key check of the Toolkit over the views of Tomb Editor and of the shared libraries: every key that a view asks for is in the English files.
/// </summary>
[TestClass]
public class LocalizationKeyTests
{
    [TestMethod]
    public void EveryKeyThatAViewOfTheEditorAsksFor_Resolves()
        => XamlLocalizationKeys.AssertAllResolve(XamlLocalizationKeys.FindKeys("TombEditor"), minimumCount: 300);

    [TestMethod]
    public void EveryKeyThatAViewOfTheLibrariesAsksFor_Resolves()
        => XamlLocalizationKeys.AssertAllResolve(XamlLocalizationKeys.FindKeys("TombLib"), minimumCount: 50);
}
