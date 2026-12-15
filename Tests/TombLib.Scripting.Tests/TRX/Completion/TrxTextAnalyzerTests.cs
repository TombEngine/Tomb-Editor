using Nickelony.CodeKit.Text;
using TombLib.Scripting.TRX.Completion;

namespace TombLib.Scripting.Tests.TRX.Completion;

/// <summary>
/// Direct tests for <see cref="TrxTextAnalyzer"/> completion-context analysis over a text snapshot.
/// </summary>
[TestClass]
public class TrxTextAnalyzerTests
{
	private readonly TrxTextAnalyzer _analyzer = new();

	[TestMethod]
	public void IsValidPositionForCtrlSpaceCompletion_AtDocumentStart_ReturnsTrue()
	{
		var document = new StringTextSnapshot("alpha beta");

		Assert.IsTrue(_analyzer.IsValidPositionForCtrlSpaceCompletion(document, 0));
	}

	[TestMethod]
	public void IsValidPositionForCtrlSpaceCompletion_AtDocumentEnd_ReturnsTrue()
	{
		var document = new StringTextSnapshot("alpha beta");

		Assert.IsTrue(_analyzer.IsValidPositionForCtrlSpaceCompletion(document, document.TextLength));
	}

	[TestMethod]
	public void IsValidPositionForCtrlSpaceCompletion_InMiddleOfWord_ReturnsFalse()
	{
		var document = new StringTextSnapshot("alpha beta");

		Assert.IsFalse(_analyzer.IsValidPositionForCtrlSpaceCompletion(document, 3));
	}

	[TestMethod]
	public void IsValidPositionForCtrlSpaceCompletion_OnWhitespace_ReturnsTrue()
	{
		var document = new StringTextSnapshot("alpha beta");

		Assert.IsTrue(_analyzer.IsValidPositionForCtrlSpaceCompletion(document, 5));
	}

	[TestMethod]
	public void IsValidContextForCompletion_OutsideStringLiteral_ReturnsTrue()
	{
		var document = new StringTextSnapshot("{\"key\": value}");

		Assert.IsTrue(_analyzer.IsValidContextForCompletion(document, 9));
	}

	[TestMethod]
	public void IsValidContextForCompletion_InsideStringLiteral_ReturnsFalse()
	{
		var document = new StringTextSnapshot("{\"key\": \"va");

		Assert.IsFalse(_analyzer.IsValidContextForCompletion(document, document.TextLength));
	}
}
