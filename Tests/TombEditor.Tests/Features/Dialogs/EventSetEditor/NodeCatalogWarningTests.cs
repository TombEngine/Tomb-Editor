using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Notifications;
using TombEditor.Tests.Infrastructure;
using TombLib.Utils;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

/// <summary>The window that shows the nodes says when a node catalog has an error, since some nodes are missing in its lists then.</summary>
[TestClass]
[DoNotParallelize]
public class NodeCatalogWarningTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ACatalogWithAnError_IsAWarningWhenTheWindowOpens(bool hasError)
        => StaUiThread.Run(() =>
        {
            const string Problem = "The node catalog Doors.lua has an error.";

            using var scope = new DialogServiceScope();
            using var workspace = Workspace.Create();
            var problems = (List<string>)ScriptingUtils.NodeCatalogProblems;
            var warnings = new List<string>();

            using IDisposable listening = workspace.Hear(message =>
            {
                if (message is NotificationPostedMessage { Type: PopupType.Warning } warning)
                    warnings.Add(warning.Text);
            });

            if (hasError)
                problems.Add(Problem);

            try
            {
                workspace.MakeTool<EventSetEditorWindowViewModel>(false).OnWindowClosed();
            }
            finally
            {
                _ = problems.Remove(Problem);
            }

            CollectionAssert.AreEqual(hasError ? new[] { Problem } : [], warnings);
        });
}
