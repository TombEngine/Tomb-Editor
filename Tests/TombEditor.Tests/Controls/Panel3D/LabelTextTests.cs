using TombEditor.Controls.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>The lines of a label, which are broken where they would be too long.</summary>
[TestClass]
public sealed class LabelTextTests
{
    [TestMethod]
    [DataRow("one two", "one two")]
    [DataRow("one two three", "one two\nthree")]
    [DataRow("one two\nthree four five", "one two\nthree four\nfive")]
    [DataRow("a verylongword b", "a\nverylongword\nb")]
    [DataRow("one\n\ntwo", "one\n\ntwo")]
    public void ALineIsBrokenBetweenTwoWords(string text, string expected)
        => Assert.AreEqual(expected, LabelText.BreakLines(text, 10));
}
