using TombLib.Scripting.Editing;

namespace TombLib.Scripting.Tests.Editing;

[TestClass]
public class TextPagesTests
{
	[TestMethod]
	public void PagesKeepTheLineTerminatorsOfTheText_AndOneAfterTheOtherGiveTheTextBack()
	{
		const string text = "one\r\ntwo\nthree\rfour";

		TextPage first = TextPages.Read(text, 0, 2, 1000);
		TextPage second = TextPages.Read(text, first.NextLine ?? -1, 2, 1000);

		Assert.AreEqual("one\r\ntwo\n", first.Text);
		Assert.AreEqual((0, 2, 4, (int?)2, false), (first.StartLine, first.LineCount, first.TotalLines, first.NextLine, first.IsCut));
		Assert.AreEqual("three\rfour", second.Text);
		Assert.IsNull(second.NextLine);
		Assert.AreEqual(text, first.Text + second.Text);
	}

	[TestMethod]
	public void APageEndsBeforeTheLineThatWouldMakeItLongerThanTheCharacterLimit()
	{
		TextPage page = TextPages.Read("aaaa\nbbbb\ncccc\n", 0, 10, 12);

		Assert.AreEqual("aaaa\nbbbb\n", page.Text);
		Assert.AreEqual(2, page.NextLine);
		Assert.IsFalse(page.IsCut);
	}

	[TestMethod]
	public void AFirstLineLongerThanAPageIsCut_AndTheNextPageStartsAtTheLineAfterIt()
	{
		TextPage page = TextPages.Read("short\n0123456789\nend", 1, 5, 4);

		Assert.AreEqual("0123", page.Text);
		Assert.AreEqual((1, 1, (int?)2), (page.StartLine, page.LineCount, page.NextLine));
		Assert.IsTrue(page.IsCut);

		TextPage last = TextPages.Read("0123456789", 0, 5, 4);

		Assert.IsTrue(last.IsCut);
		Assert.IsNull(last.NextLine);
	}

	[TestMethod]
	public void AnEmptyTextHasOneEmptyLine_AndAStartPastTheEndGivesAnEmptyPage()
	{
		TextPage empty = TextPages.Read(string.Empty, 0, 10, 10);
		TextPage past = TextPages.Read("a\nb\n", 9, 10, 10);

		Assert.AreEqual(("", 1, 1, (int?)null), (empty.Text, empty.LineCount, empty.TotalLines, empty.NextLine));
		Assert.AreEqual(("", 3, 0, 3, (int?)null), (past.Text, past.StartLine, past.LineCount, past.TotalLines, past.NextLine));
	}

	[TestMethod]
	public void ANegativeStartOrALimitBelowOneIsRefused()
	{
		Assert.ThrowsException<ArgumentOutOfRangeException>(() => TextPages.Read("a", -1, 1, 1));
		Assert.ThrowsException<ArgumentOutOfRangeException>(() => TextPages.Read("a", 0, 0, 1));
		Assert.ThrowsException<ArgumentOutOfRangeException>(() => TextPages.Read("a", 0, 1, 0));
	}
}
