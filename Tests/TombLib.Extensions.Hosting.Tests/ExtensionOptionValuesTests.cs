using System.Collections.Generic;
using System.Numerics;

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

    [TestMethod]
    public void AColorIsKeptAsAPersonWritesIt_AndAWrongOneIsTheDefault()
    {
        var color = new ColorOption("Color", "Color", new Vector3(1.0f, 0.5f, 0.0f));
        IReadOnlyDictionary<string, string> stored = ExtensionOptionValues.Write(new Dictionary<string, string>(), [("A", color, new Vector3(0.2f, 0.0f, 1.0f))]);

        Assert.AreEqual("#3300FF", stored.Values.Single());
        Assert.AreEqual(new Vector3(0.2f, 0.0f, 1.0f), ExtensionOptionValues.Read(stored, "A", color));
        Assert.AreEqual(0, ExtensionOptionValues.Write(stored, [("A", color, color.Default)]).Count, "The default is not stored.");

        foreach (string wrong in new[] { "", "red", "#12", "#GG0000", "3300FF", "#3300FF00", "# 300FF" })
            Assert.AreEqual(color.Default, ExtensionOptionValues.Read(new Dictionary<string, string> { ["A/Color"] = wrong }, "A", color), wrong);

        foreach (Vector3 wrong in new[] { new Vector3(1.1f, 0.0f, 0.0f), new Vector3(0.0f, -0.1f, 0.0f), new Vector3(0.0f, 0.0f, float.NaN) })
        {
            Assert.IsFalse(ExtensionOptionValues.TryParse(color, ExtensionOptionValues.ToText(wrong), out _), $"{wrong}");
            Assert.IsFalse(ExtensionOptionValues.HasValidDefault(color with { Default = wrong }), $"{wrong}");
        }
    }
}
