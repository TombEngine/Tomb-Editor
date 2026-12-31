using TestSupport;
using WadTool.Features.Main;
using WadTool.Services;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Main;

/// <summary>The questions of the object operations as the user reads them.</summary>
[TestClass]
[DoNotParallelize]
public sealed class WadObjectPromptsTests
{
    [TestMethod]
    [DataRow(1, "Do you really want to delete the selected object?")]
    [DataRow(12, "Do you really want to delete 12 selected objects?")]
    public void TheDeleteQuestionNamesTheNumberOfObjects(int count, string expected)
    {
        StaUiThread.Run(() =>
        {
            using var answer = new MessageBoxAnswer("No");

            Assert.IsFalse(new WadObjectPrompts(new WadToolWindowSlot()).ConfirmDeleteObjects(count));
            Assert.AreEqual(expected, answer.Text);
        });
    }
}
