using TombEditor.Features.Dialogs.Static;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.Static;

/// <summary>
/// The static mesh window shows the OCB of its object, so OK without an edit changes nothing.
/// </summary>
[TestClass]
[DoNotParallelize]
public class StaticWindowViewModelTests
{
    [TestMethod]
    [DataRow((short)0)]
    [DataRow((short)8)]
    [DataRow((short)4100)]
    [DataRow((short)-32760)]
    public void OkWithoutAnEditKeepsTheOcb(short ocb)
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create(TRVersion.Game.TRNG);
        var instance = new StaticInstance { Ocb = ocb };
        workspace.Room.AddObject(workspace.Level, instance);
        var viewModel = workspace.MakeWindow<StaticWindowViewModel>(instance);

        Assert.AreEqual(ocb.ToString(), viewModel.OcbText);

        viewModel.ConfirmCommand.Execute(null);

        Assert.AreEqual(ocb, instance.Ocb);
    }

    [TestMethod]
    public void ACheckBoxChangesOnlyItsFlag()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create(TRVersion.Game.TRNG);
        var instance = new StaticInstance { Ocb = -32768 };
        workspace.Room.AddObject(workspace.Level, instance);
        var viewModel = workspace.MakeWindow<StaticWindowViewModel>(instance);

        viewModel.DisableCollision = true;

        viewModel.ConfirmCommand.Execute(null);

        Assert.AreEqual((ushort)(0x8000 | (ushort)StaticMeshFlags.DisableCollision), (ushort)instance.Ocb);
    }
}
