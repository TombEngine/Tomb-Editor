using System.Numerics;
using TombEditor.Features.Dialogs.Transform;
using TombEditor.Lighting;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.Transform;

/// <summary>The transform window tries every value out at once, and OK makes one undo step of them.</summary>
[TestClass]
[DoNotParallelize]
public sealed class TransformWindowViewModelTests
{
    [TestMethod]
    [DataRow(false, true, false)]
    [DataRow(true, false, false)]
    [DataRow(true, true, true)]
    public void OnlyOkWithAChange_IsAStep(bool change, bool ok, bool step)
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var light = new LightInstance(LightType.Spot) { Position = new Vector3(3072.0f, 512.0f, 3072.0f) };

        _ = workspace.Room.AddObject(workspace.Level, light);

        Vector3 before = light.Position;
        var viewModel = workspace.MakeWindow<TransformWindowViewModel>(light);

        if (change)
        {
            viewModel.TranslationX += 256;
            viewModel.TranslationZ += 512;
            Assert.AreEqual(before + new Vector3(256.0f, 0.0f, 512.0f), light.Position);
        }

        if (ok)
            viewModel.ConfirmCommand.Execute(null);
        else
            viewModel.CancelCommand.Execute(null);

        Assert.AreEqual(step, workspace.Undo.UndoPossible);

        if (step)
        {
            workspace.Undo.Undo();
            Assert.IsFalse(workspace.Undo.UndoPossible);
        }

        Assert.AreEqual(before, light.Position);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ABoxVolumeHasALengthForEachAxis(bool ok)
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var box = new BoxVolumeInstance { Position = new Vector3(3072.0f, 512.0f, 3072.0f), Size = new Vector3(1024.0f, 700.0f, 2048.0f) };
        Vector3 size = box.Size;

        _ = workspace.Room.AddObject(workspace.Level, box);

        var viewModel = workspace.MakeWindow<TransformWindowViewModel>(box);

        Assert.IsTrue(viewModel.IsScaleEnabled);
        Assert.IsTrue(viewModel.HasSize);
        Assert.AreEqual(700m, viewModel.ScaleY);

        viewModel.ScaleX = 1500m;
        viewModel.ScaleZ = 333m;
        Assert.AreEqual(new Vector3(1500.0f, 700.0f, 333.0f), box.Size);

        if (ok)
            viewModel.ConfirmCommand.Execute(null);
        else
            viewModel.CancelCommand.Execute(null);

        Assert.AreEqual(ok, workspace.Undo.UndoPossible);

        if (ok)
            workspace.Undo.Undo();

        Assert.AreEqual(size, box.Size);
    }

    [TestMethod]
    public void AnObjectWithAScale_HasOneForAllAxes()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        var sphere = new SphereVolumeInstance { Position = new Vector3(3072.0f, 512.0f, 3072.0f) };

        _ = workspace.Room.AddObject(workspace.Level, sphere);

        var viewModel = workspace.MakeWindow<TransformWindowViewModel>(sphere);
        viewModel.ScaleX = 3m;

        Assert.IsFalse(viewModel.HasSize);
        Assert.AreEqual(3.0f, sphere.Scale);
        Assert.AreEqual(3m, viewModel.ScaleY);
        Assert.AreEqual(3m, viewModel.ScaleZ);
    }

    // An extension reads the light at each notice of a change, also of a room that is not lit yet, and the light that it read once is kept.
    [TestMethod]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public void TheLightOfAWaitingRoom_FollowsEachNumberAndTheEnd(bool ok, bool isReadBefore)
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        LightInstance light = AddLight(workspace);
        Vector3[] before = CalculateLight(workspace.Room);

        Assert.IsTrue(workspace.Room.PendingRelight);

        if (isReadBefore)
            AssertLightIsNew(workspace);

        var viewModel = workspace.MakeWindow<TransformWindowViewModel>(light);

        viewModel.TranslationX += 1024;
        AssertLightIsNew(workspace);
        viewModel.TranslationX += 1024;
        AssertLightIsNew(workspace);
        CollectionAssert.AreNotEqual(before, CalculateLight(workspace.Room));

        if (ok)
            viewModel.ConfirmCommand.Execute(null);
        else
            viewModel.CancelCommand.Execute(null);

        viewModel.OnClosed();
        AssertLightIsNew(workspace);
        Assert.AreEqual(!ok, before.SequenceEqual(workspace.Lighting.GetLight(workspace.Room)));
        Assert.IsTrue(workspace.Room.PendingRelight);
    }

    // A level that was just opened is lit. Its rooms keep that light until OK, which is a change to somebody who reads the light.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheEndOfALitRoom_IsTold(bool ok)
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        LightInstance light = AddLight(workspace);

        workspace.Room.Rebuild(relight: true);
        Assert.IsFalse(workspace.Room.PendingRelight);

        Vector3[] before = [.. workspace.Lighting.GetLight(workspace.Room)];
        var viewModel = workspace.MakeWindow<TransformWindowViewModel>(light);

        viewModel.TranslationX += 1024;

        long number = workspace.Document.ChangeNumber;

        if (ok)
            viewModel.ConfirmCommand.Execute(null);
        else
            viewModel.CancelCommand.Execute(null);

        viewModel.OnClosed();
        Assert.AreNotEqual(number, workspace.Document.ChangeNumber);
        AssertLightIsNew(workspace);
        Assert.AreEqual(!ok, before.SequenceEqual(workspace.Lighting.GetLight(workspace.Room)));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void InTheLightingMode_EachNumberLightsTheRoomOnce(bool ok)
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        LightInstance light = AddLight(workspace);

        workspace.Modes.SwitchMode(EditorMode.Lighting);
        Assert.IsFalse(workspace.Room.PendingRelight);

        int relit = 0;
        using IDisposable heard = workspace.Hear(message => relit += message is RoomsRelitMessage ? 1 : 0);
        var viewModel = workspace.MakeWindow<TransformWindowViewModel>(light);

        for (int number = 1; number <= 3; number++)
        {
            viewModel.TranslationX += 1024;
            Assert.AreEqual((number, false), (relit, workspace.Room.PendingRelight));
            AssertLightIsNew(workspace);
        }

        if (ok)
            viewModel.ConfirmCommand.Execute(null);
        else
            viewModel.CancelCommand.Execute(null);

        viewModel.OnClosed();

        // The room is lit for the last number already, and a cancel lights it for the place that comes back.
        Assert.AreEqual((ok ? 3 : 4, false), (relit, workspace.Room.PendingRelight));
        Assert.AreSame(workspace.Room.Drawn.Colors, workspace.Lighting.GetLight(workspace.Room));
        AssertLightIsNew(workspace);
    }

    private static LightInstance AddLight(Workspace workspace)
    {
        var light = new LightInstance(LightType.Point) { Position = new Vector3(3072.0f, 512.0f, 3072.0f), Intensity = 1.0f, InnerRange = 1.0f, OuterRange = 5.0f };

        _ = workspace.Room.AddObject(workspace.Level, light);

        return light;
    }

    private static void AssertLightIsNew(Workspace workspace)
        => CollectionAssert.AreEqual(CalculateLight(workspace.Room), workspace.Lighting.GetLight(workspace.Room).ToArray());

    private static Vector3[] CalculateLight(Room room)
    {
        var light = new Vector3[room.Drawn.Positions.Count];

        room.RoomLight.CalculateVertexColors(room, highQuality: false, light);

        return light;
    }
}
