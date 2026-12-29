using TombLib.Utils;

namespace TombLib.Data.Tests.Utils;

/// <summary>A text of the user on one line: line breaks become spaces, and a text that is too long ends with a whole character.</summary>
[TestClass]
public class SingleLineTextTests
{
    [TestMethod]
    [DataRow("a platform moves here", "a platform moves here")]
    [DataRow("one\r\ntwo\n\n\tthree\n", "one two three")]
    [DataRow("one\u2028two", "one two")]
    [DataRow("  spaces stay  ", "  spaces stay  ")]
    [DataRow("", "")]
    public void LineBreaksBecomeSpaces(string text, string expected)
        => Assert.AreEqual(expected, SingleLineText.Fit(text, 200));

    [TestMethod]
    [DataRow("abcdef", 4, "abcd")]
    [DataRow("abc def", 4, "abc")]
    [DataRow("abc\U0001F600", 5, "abc\U0001F600")]
    [DataRow("abc\U0001F600", 4, "abc")]
    [DataRow("abe\u0301f", 3, "ab")]
    [DataRow("a\U0001F469\u200D\U0001F680b", 5, "a")]
    public void ALongTextEndsWithAWholeCharacter(string text, int maxLength, string expected)
        => Assert.AreEqual(expected, SingleLineText.Fit(text, maxLength));
}
