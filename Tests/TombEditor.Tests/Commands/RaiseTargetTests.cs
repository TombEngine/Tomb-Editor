using TombEditor.Commands;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands;

/// <summary>What the raise keys take while sectors and an object are selected.</summary>
[TestClass]
[DoNotParallelize]
public sealed class RaiseTargetTests
{
    [TestMethod]
    public void ATriggerThatIsSelectedAfterTheSectorsLeavesThemTheTarget()
    {
        using Workspace workspace = Workspace.Create();
        Room room = workspace.Room;
        var trigger = new TriggerInstance(new RectangleInt2(2, 2, 2, 2));
        int height = room.Sectors[2, 2].Floor.XnZn;

        room.AddObject(workspace.Level, trigger);
        workspace.Selection.SelectSectors(new SectorSelection { Region = trigger.Area });
        workspace.Selection.SelectObject(trigger);

        HostedCommands.GetCommand("RaiseQA1Click", workspace.Get<ILevelSessionHost>()).Execute(null);

        Assert.IsTrue(room.Sectors[2, 2].Floor.XnZn > height);
    }
}
