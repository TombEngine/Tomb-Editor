using TestSupport;
using TombLib.Updates;

namespace TombEditor.Tests;

/// <summary>The packages of the program and the list of the licenses, which its About window shows, are the same.</summary>
[TestClass]
public class ShippedPackageTests
{
    [TestMethod]
    public void EveryPackageOfTheProgramIsInTheListOfTheLicenses()
        => ShippedPackages.AssertListed(SuiteApp.TombEditor);
}
