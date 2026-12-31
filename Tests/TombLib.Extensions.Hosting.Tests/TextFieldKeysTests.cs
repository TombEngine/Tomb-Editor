using Nickelony.Toolkit.KeyBindings;

namespace TombLib.Extensions.Hosting.Tests;

[TestClass]
public sealed class TextFieldKeysTests
{
    [TestMethod]
    [DataRow("Ctrl+K", true)]
    [DataRow("Ctrl+Shift+C", true)]
    [DataRow("Alt+Left", true)]
    [DataRow("F2", true)]
    [DataRow("K", false)]
    [DataRow("Ctrl+A", false)]
    [DataRow("Ctrl+C", false)]
    [DataRow("Ctrl+V", false)]
    [DataRow("Ctrl+X", false)]
    [DataRow("Ctrl+Y", false)]
    [DataRow("Ctrl+Z", false)]
    [DataRow("Ctrl+Left", false)]
    [DataRow("Ctrl+Shift+End", false)]
    public void AnExtensionGetsNoKeyThatATextFieldUses(string key, bool canBeKey)
    {
        Assert.IsTrue(KeyStroke.TryParse(key, out KeyStroke stroke));
        Assert.AreEqual(canBeKey, TextFieldKeys.LeaveFree(stroke));
    }
}
