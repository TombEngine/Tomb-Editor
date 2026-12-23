using TombLib.LuaProperties;
using TombLib.WPF.ViewModels;

namespace TombLib.Tests.ViewModels;

/// <summary>The rows of the Lua property grid give the name that scripts use for a property, not the one that the grid shows.</summary>
[TestClass]
public class LuaPropertyGridViewModelTests
{
    [TestMethod]
    public void ARowCopiesTheInternalNameOfItsProperty()
    {
        var copied = new List<string>();
        var viewModel = new LuaPropertyGridViewModel(copied.Add);

        viewModel.Load([Define("Damage", "damage"), Define("Hit points", "hitPoints")], container: null);
        viewModel.Properties[1].CopyInternalNameCommand.Execute(null);

        CollectionAssert.AreEqual(new[] { "hitPoints" }, copied);
    }

    [TestMethod]
    public void ARowThatIsDisabledStillCopiesItsName()
    {
        var copied = new List<string>();
        var viewModel = new LuaPropertyGridViewModel(copied.Add);
        LuaPropertyDefinition definition = Define("Damage", "damage");
        definition.ReplacesOCB = true;

        viewModel.Load([definition], container: null, isOCBSet: true);
        LuaPropertyRowViewModel row = viewModel.Properties.Single();

        Assert.IsFalse(row.IsEnabled);
        Assert.IsTrue(row.CopyInternalNameCommand.CanExecute(null));

        row.CopyInternalNameCommand.Execute(null);
        CollectionAssert.AreEqual(new[] { "damage" }, copied);
    }

    private static LuaPropertyDefinition Define(string displayName, string internalName)
        => new() { DisplayName = displayName, InternalName = internalName, Type = LuaPropertyType.Float };
}
