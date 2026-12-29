using System.Numerics;
using TombEditor.Features.Dialogs.Transform;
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
}
