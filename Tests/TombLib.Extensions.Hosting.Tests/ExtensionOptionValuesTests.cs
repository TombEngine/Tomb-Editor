using System.Collections.Generic;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The texts that the settings keep for the options of extensions.
/// </summary>
[TestClass]
public sealed class ExtensionOptionValuesTests
{
    private static readonly NumberOption s_steps = new("Steps", "Steps", 4, 1, 9);

    [TestMethod]
    public void AnExtensionThatWritesItsIdInAnotherCase_KeepsItsOptions()
    {
        IReadOnlyDictionary<string, string> stored = ExtensionOptionValues.Write(new Dictionary<string, string> { ["Someone.Else/Steps"] = "2" }, [("Someone.Tool", s_steps, 7.0)]);

        Assert.AreEqual(7.0, ExtensionOptionValues.Read(stored, "someone.tool", s_steps));
        Assert.AreEqual(1, ExtensionOptionValues.GetStored(stored, "someone.TOOL").Count);

        stored = ExtensionOptionValues.Write(stored, [("someone.tool", s_steps, 8.0)]);
        Assert.AreEqual(2, stored.Count, "The old text is gone.");
        Assert.AreEqual(8.0, ExtensionOptionValues.Read(stored, "Someone.Tool", s_steps));

        stored = ExtensionOptionValues.Write(stored, [("SOMEONE.Tool", s_steps, 4.0)]);
        Assert.AreEqual("Someone.Else/Steps", stored.Keys.Single(), "A default is not stored.");
    }
}
