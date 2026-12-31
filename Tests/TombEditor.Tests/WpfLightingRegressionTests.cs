using System.Numerics;
using TombEditor.Features.Dialogs.Transform;
using TombEditor.Lighting;
using TombEditor.Lights;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.WPF.Services;

namespace TombEditor.Tests;

[TestClass]
[DoNotParallelize]
public class WpfLightingRegressionTests
{
    [TestMethod]
    public void LightPropertyUndoAndRedoRestoreAllEditableProperties()
    {
        using var workspace = CreateWorkspace();
        var light = AddLight(workspace);
        var original = (LightInstance)light.Clone();
        var undo = new ChangeObjectPropertyUndoInstance(workspace.Undo, light);

        light.Color = new Vector3(0.25f, 0.5f, 0.75f);
        light.Type = LightType.Spot;
        light.Quality = LightQuality.High;
        light.Intensity = 0.75f;
        light.InnerRange = 2.0f;
        light.OuterRange = 8.0f;
        light.InnerAngle = 15.0f;
        light.OuterAngle = 45.0f;
        light.RotationX = 30.0f;
        light.RotationY = 90.0f;
        light.Enabled = false;
        light.IsObstructedByRoomGeometry = false;
        light.IsDynamicallyUsed = false;
        light.IsStaticallyUsed = false;
        light.IsUsedForImportedGeometry = false;
        light.CastDynamicShadows = true;

        var changed = (LightInstance)light.Clone();
        var redo = undo.RedoInstance();
        undo.UndoAction();

        AssertLightPropertiesEqual(original, light);
        Assert.IsTrue(light.Room.PendingRelight);

        redo.UndoAction();

        AssertLightPropertiesEqual(changed, light);
    }

    [TestMethod]
    public void DynamicLightChangeCanRecordUndoWithoutInvalidatingLighting()
    {
        using var workspace = CreateWorkspace();
        var light = AddLight(workspace);
        workspace.Selection.SelectObject(light);

        workspace.Get<LightEdits>().Set(light, false, static (current, value) => current.IsDynamicallyUsed == value,
            static (current, value) => current.IsDynamicallyUsed = value, relight: false);

        Assert.IsFalse(light.IsDynamicallyUsed);
        Assert.IsFalse(light.Room.PendingRelight);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.IsTrue(light.IsDynamicallyUsed);
    }

    [TestMethod]
    public void ConfirmingDeferredLightTransformInvalidatesLighting()
    {
        using var workspace = CreateWorkspace();
        var light = AddLight(workspace);
        var viewModel = CreateTransform(workspace, light);

        viewModel.TranslationX += 128;

        Assert.AreEqual(128.0f, light.Position.X);
        Assert.IsFalse(light.Room.PendingRelight);

        viewModel.ConfirmCommand.Execute(null);
        viewModel.OnClosed();

        Assert.AreEqual(128.0f, light.Position.X);
        Assert.IsTrue(light.Room.PendingRelight);
        Assert.AreEqual(true, viewModel.DialogResult);
    }

    [TestMethod]
    public void ClosingWithoutConfirmationRestoresTransform()
    {
        using var workspace = CreateWorkspace();
        var light = AddLight(workspace);
        light.Position = new Vector3(128.0f, 256.0f, 512.0f);
        light.RotationX = 15.0f;
        light.RotationY = 30.0f;
        var viewModel = CreateTransform(workspace, light);

        viewModel.TranslationX += 128;
        viewModel.TranslationY += 64;
        viewModel.RotationX = 45;
        viewModel.RotationY = 90;
        viewModel.OnClosed();

        Assert.AreEqual(new Vector3(128.0f, 256.0f, 512.0f), light.Position);
        Assert.AreEqual(15.0f, light.RotationX);
        Assert.AreEqual(30.0f, light.RotationY);
        Assert.AreNotEqual(true, viewModel.DialogResult);
    }

    [TestMethod]
    public void CancelAndSubsequentClosingRestoreAndRelightOnlyOnce()
    {
        using var workspace = CreateWorkspace();
        var light = AddLight(workspace);
        workspace.Modes.SwitchMode(EditorMode.Lighting);
        var viewModel = CreateTransform(workspace, light);
        viewModel.TranslationX += 128;
        int lightingEvents = 0;
        workspace.Hear(eventObject =>
        {
            if (eventObject is RoomsRelitMessage)
                lightingEvents++;
        });

        viewModel.CancelCommand.Execute(null);
        viewModel.OnClosed();

        Assert.AreEqual(Vector3.Zero, light.Position);
        Assert.AreEqual(1, lightingEvents);
        Assert.IsFalse(light.Room.PendingRelight);
    }

    [TestMethod]
    public void ConfirmWithoutChangesDoesNotCreateUndoOrDirtyLevel()
    {
        using var workspace = CreateWorkspace();
        var light = AddLight(workspace);
        var viewModel = CreateTransform(workspace, light);
        workspace.Document.MarkSaved();

        viewModel.ConfirmCommand.Execute(null);
        viewModel.OnClosed();

        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Document.HasUnsavedChanges);
        Assert.IsFalse(light.Room.PendingRelight);
    }

    [TestMethod]
    public void ClosingAfterLeavingLightingModeRestoresWithoutRelight()
    {
        using var workspace = CreateWorkspace();
        var light = AddLight(workspace);
        workspace.Modes.SwitchMode(EditorMode.Lighting);
        var viewModel = CreateTransform(workspace, light);
        viewModel.TranslationX += 128;
        Assert.IsFalse(light.Room.PendingRelight);

        workspace.Modes.SwitchMode(EditorMode.Geometry);
        viewModel.OnClosed();

        // Relighting follows the editor mode: nothing is relit outside Lighting mode.
        Assert.AreEqual(Vector3.Zero, light.Position);
        Assert.IsFalse(light.Room.PendingRelight);
    }

    [TestMethod]
    public void ReturningToOriginalTransformAfterImmediatePreviewDoesNotRelightOnConfirm()
    {
        using var workspace = CreateWorkspace();
        var light = AddLight(workspace);
        workspace.Modes.SwitchMode(EditorMode.Lighting);
        var viewModel = CreateTransform(workspace, light);
        decimal originalX = viewModel.TranslationX;
        viewModel.TranslationX += 128;

        workspace.Modes.SwitchMode(EditorMode.Geometry);
        viewModel.TranslationX = originalX;
        viewModel.ConfirmCommand.Execute(null);

        // Relighting follows the editor mode: nothing is relit outside Lighting mode.
        Assert.AreEqual(Vector3.Zero, light.Position);
        Assert.IsFalse(light.Room.PendingRelight);
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ClosingWithoutChangesDoesNotDirtyLevel(bool useCancel)
    {
        using var workspace = CreateWorkspace();
        var light = AddLight(workspace);
        var viewModel = CreateTransform(workspace, light);
        workspace.Document.MarkSaved();

        if (useCancel)
            viewModel.CancelCommand.Execute(null);

        viewModel.OnClosed();

        Assert.IsFalse(workspace.Document.HasUnsavedChanges);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsFalse(light.Room.PendingRelight);
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ReturningToOriginalTransformAfterImmediatePreviewDoesNotRelightOnClose(bool useCancel)
    {
        using var workspace = CreateWorkspace();
        var light = AddLight(workspace);
        workspace.Modes.SwitchMode(EditorMode.Lighting);
        var viewModel = CreateTransform(workspace, light);
        decimal originalX = viewModel.TranslationX;
        viewModel.TranslationX += 128;

        workspace.Modes.SwitchMode(EditorMode.Geometry);
        viewModel.TranslationX = originalX;

        if (useCancel)
            viewModel.CancelCommand.Execute(null);

        viewModel.OnClosed();

        // Relighting follows the editor mode: nothing is relit outside Lighting mode.
        Assert.AreEqual(Vector3.Zero, light.Position);
        Assert.IsFalse(light.Room.PendingRelight);
    }

    private static Workspace CreateWorkspace() =>
        new(TestSettings.Create(), Level.CreateSimpleLevel());

    private static LightInstance AddLight(Workspace workspace)
    {
        var room = workspace.Level.Rooms[0];
        var light = new LightInstance(LightType.Point);
        room.AddObject(workspace.Level, light);
        room.RebuildLighting(highQualityLighting: false);
        return light;
    }

    private static TransformWindowViewModel CreateTransform(Workspace workspace, LightInstance light) =>
        workspace.MakeWindow<TransformWindowViewModel>(light, new LocalizationService());

    private static void AssertLightPropertiesEqual(LightInstance expected, LightInstance actual)
    {
        Assert.AreEqual(expected.Color, actual.Color);
        Assert.AreEqual(expected.Type, actual.Type);
        Assert.AreEqual(expected.Quality, actual.Quality);
        Assert.AreEqual(expected.Intensity, actual.Intensity);
        Assert.AreEqual(expected.InnerRange, actual.InnerRange);
        Assert.AreEqual(expected.OuterRange, actual.OuterRange);
        Assert.AreEqual(expected.InnerAngle, actual.InnerAngle);
        Assert.AreEqual(expected.OuterAngle, actual.OuterAngle);
        Assert.AreEqual(expected.RotationX, actual.RotationX);
        Assert.AreEqual(expected.RotationY, actual.RotationY);
        Assert.AreEqual(expected.Enabled, actual.Enabled);
        Assert.AreEqual(expected.IsObstructedByRoomGeometry, actual.IsObstructedByRoomGeometry);
        Assert.AreEqual(expected.IsDynamicallyUsed, actual.IsDynamicallyUsed);
        Assert.AreEqual(expected.IsStaticallyUsed, actual.IsStaticallyUsed);
        Assert.AreEqual(expected.IsUsedForImportedGeometry, actual.IsUsedForImportedGeometry);
        Assert.AreEqual(expected.CastDynamicShadows, actual.CastDynamicShadows);
    }
}
