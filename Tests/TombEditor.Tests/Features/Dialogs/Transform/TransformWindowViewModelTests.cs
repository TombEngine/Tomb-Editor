using System.Numerics;
using TombEditor.Features.Dialogs.Transform;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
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
        using var editor = UndoTestSupport.CreateEditor();
        var light = new LightInstance(LightType.Spot) { Position = new Vector3(3072.0f, 512.0f, 3072.0f) };

        _ = editor.SelectedRoom.AddObject(editor.Level, light);

        Vector3 before = light.Position;
        var viewModel = editor.MakeWindow<TransformWindowViewModel>(light);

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

        Assert.AreEqual(step, editor.UndoManager.UndoPossible);

        if (step)
        {
            editor.UndoManager.Undo();
            Assert.IsFalse(editor.UndoManager.UndoPossible);
        }

        Assert.AreEqual(before, light.Position);
    }
}
