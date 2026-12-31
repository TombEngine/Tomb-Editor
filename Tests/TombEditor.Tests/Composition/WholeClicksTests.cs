using TestSupport;
using TombEditor.Commands;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The heights in the engines whose collision knows whole clicks only: the geometry commands take any step height there too.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WholeClicksTests
{
    [TestMethod]
    public void TheGeometryCommandsTakeAnyStepHeight()
    {
        WithWorkspace(FixtureKind.Tr2, static (workspace, handles) =>
        {
            int before = handles.Hall.Sectors[6, 2].Floor.XnZn;

            workspace.Get<SectorServices>().Raise(handles.Hall, new RectangleInt2(6, 2, 6, 2), 64, SectorVerticalPart.QA, false, false, ArrowType.EntireFace);

            Assert.AreEqual(before + 64, handles.Hall.Sectors[6, 2].Floor.XnZn);
        });
    }

    private static void WithWorkspace(FixtureKind kind, Action<Workspace, FixtureHandles> body)
    {
        StaWorker.Run(
            "A whole clicks test",
            () =>
            {
                using var guard = new WindowCreationGuard();

                (Workspace workspace, FixtureHandles handles) = FixtureWorkspace.Create(kind);

                using (workspace)
                    body(workspace, handles);

                return 0;
            });
    }
}
