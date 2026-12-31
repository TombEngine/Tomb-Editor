using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Windows.Input;
using TestSupport;
using TombLib;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.StaticEditor;
using WadTool.Services;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.StaticEditor;

/// <summary>The undo steps of the static editor.</summary>
[TestClass]
[DoNotParallelize]
public sealed class StaticEditorUndoTests
{
    [TestMethod]
    public void EveryChangeOfTheStaticIsOneStep()
    {
        Run((host, editor, panel, _, _) =>
        {
            host.Editors.OnEditMesh = static mesh =>
            {
                mesh.VertexPositions[0] += Vector3.UnitX;
                return mesh;
            };

            UndoSteps.Check(editor.History.UndoCommand, editor.History.RedoCommand, () => Describe(editor, panel),
                () => Type(editor, 100, 200),
                () => editor.PositionY = 5,
                () => editor.VisBoxMinX = 4000,
                () => editor.VisBoxMaxX = 3000,
                () => editor.FixVisibilityBoxCommand.Execute(null),
                () => editor.CalculateCollisionBoxCommand.Execute(null),
                () => editor.ClearVisibilityBoxCommand.Execute(null),
                () => editor.Ambient = 77,
                () => Place(editor, panel, new Vector3(1.0f, 2.0f, 3.0f)),
                () => editor.Radius = 9,
                () => editor.Intensity = 0.75,
                () => Drag(editor, panel, static panel => panel.SelectedLight!.Position += Vector3.UnitY),
                () => Drag(editor, panel, static panel => panel.StaticRotation += Vector3.UnitX),
                () => Drag(editor, panel, static panel => panel.StaticScale *= 1.5f),
                () => Drag(editor, panel, static panel => panel.StaticScale *= new Vector3(1.0f, 2.0f, 1.0f)),
                () => Delete(editor),
                () => editor.LightingTypeIndex = 0,
                () => editor.LightingTypeIndex = 1,
                () => editor.EditMeshCommand.Execute(null),
                () => editor.RecalculateNormalsCommand.Execute(null),
                () => editor.ResetRotationCommand.Execute(null),
                () => editor.ResetScaleCommand.Execute(null),
                () => editor.ResetTranslationCommand.Execute(null),
                () => editor.Shatter = !editor.Shatter,
                () => editor.SoundIdIndex = 2,
                () => editor.ResetShatterAttributesCommand.Execute(null));
        });
    }

    [TestMethod]
    public void AnActionThatChangesNothing_LeavesNoStepAndKeepsTheRedo()
    {
        Run((host, editor, panel, _, _) =>
        {
            editor.PositionX = 5;
            editor.History.UndoCommand.Execute(null);

            editor.ResetTranslationCommand.Execute(null);
            editor.ResetRotationCommand.Execute(null);
            editor.ResetScaleCommand.Execute(null);
            Drag(editor, panel, static _ => { });

            // An editor of the mesh that is accepted as it opened.
            host.Editors.OnEditMesh = static mesh => mesh;
            editor.EditMeshCommand.Execute(null);

            Assert.IsFalse(editor.History.UndoCommand.CanExecute(null));
            Assert.IsTrue(editor.History.RedoCommand.CanExecute(null));

            using var answer = new MessageBoxAnswer("Cancel");
            Assert.IsTrue(editor.CanClose());
            Assert.IsNull(answer.Text, "The static is as it was opened, so there is nothing to save.");
        });
    }

    [TestMethod]
    public void AnUndoSelectsTheLightThatWasSelected()
    {
        Run((_, editor, panel, _, _) =>
        {
            WadLight light = panel.Static.Lights[0];
            editor.SelectedLight = editor.Lights[0];
            Delete(editor);
            Assert.IsNull(panel.SelectedLight);

            editor.History.UndoCommand.Execute(null);

            Assert.AreSame(light, panel.SelectedLight);
            Assert.AreSame(light, editor.SelectedLight?.Light);
            Assert.AreEqual(light.Radius, editor.Radius);
        });
    }

    [TestMethod]
    public void AcceptingAScaleRemembersIt_AndAnotherMeshForgetsIt()
    {
        Run((host, editor, panel, _, _) =>
        {
            var before = editor.WorkingStatic.Mesh;

            Drag(editor, panel, static panel => panel.StaticScale *= 2.0f);
            editor.SaveCommand.Execute(null);

            var saved = host.Wads.Destination!.Statics[editor.WorkingStatic.Id];
            Assert.AreEqual(new Vector3(4.0f), saved.ScaleNote!.Factors);
            Assert.AreEqual(before.VertexPositions[0] * 4.0f, saved.Mesh.VertexPositions[0]);
        });

        Run((_, editor, _, _, _) =>
        {
            editor.WorkingStatic.ScaleNote = new WadScaleNote { Factors = new Vector3(4.0f) };
            editor.CalculateVisibilityBoxCommand.Execute(null);

            editor.ReplaceMesh(WadMesh.Empty.Clone());
            editor.CalculateCollisionBoxCommand.Execute(null);
            Assert.IsNull(editor.WorkingStatic.ScaleNote);

            editor.History.UndoCommand.Execute(null);
            Assert.AreEqual(new Vector3(4.0f), editor.WorkingStatic.ScaleNote!.Factors);
        });
    }

    [TestMethod]
    public void TheUndoKeysWorkFromANumberThatIsTyped()
    {
        Run((_, editor, panel, view, window) =>
        {
            window.TypeAndEnter(view, "PositionX", "100");
            InputWindow.Type(view, "PositionX", "200");

            Assert.IsTrue(window.Press(Key.Z, ModifierKeys.Control));
            Assert.AreEqual(100.0f, panel.StaticPosition.X);
            Assert.IsTrue(window.Press(Key.Z, ModifierKeys.Control));
            Assert.AreEqual(0.0f, panel.StaticPosition.X);
            Assert.AreEqual(0.0, editor.PositionX);
            Assert.IsTrue(window.Press(Key.Y, ModifierKeys.Control));
            Assert.AreEqual(100.0, editor.PositionX);
        });
    }

    // Types numbers into the X field and leaves it.
    private static void Type(StaticEditorWindowViewModel editor, params double[] numbers)
    {
        foreach (double number in numbers)
            editor.PositionX = number;

        editor.History.EndEdit();
    }

    // Places a light as a click in the view does, and selects it.
    private static void Place(StaticEditorWindowViewModel editor, PanelRenderingStaticEditor panel, Vector3 position)
    {
        panel.PlaceLight(position);
        editor.SelectedLight = editor.Lights[^1];
    }

    private static void Delete(StaticEditorWindowViewModel editor)
    {
        using var answer = new MessageBoxAnswer("Yes");
        editor.DeleteLightCommand.Execute(null);
    }

    // Changes the static twice as a gizmo does, between two presses of the button.
    private static void Drag(StaticEditorWindowViewModel editor, PanelRenderingStaticEditor panel, Action<PanelRenderingStaticEditor> move)
    {
        editor.History.EndEdit();

        for (int i = 0; i < 2; i++)
        {
            move(panel);
            panel.OnGizmoMoved();
        }
    }

    private static string Describe(StaticEditorWindowViewModel editor, PanelRenderingStaticEditor panel)
    {
        WadStatic item = editor.WorkingStatic;

        string[] lines =
        [
            $"{item.VisibilityBox} {item.CollisionBox} {item.AmbientLight} {item.Shatter} {item.ShatterSoundID} {item.Mesh.LightingType}",
            $"{editor.VisBoxMinX} {editor.VisBoxMaxX} {editor.IsVisibilityBoxUpsideDown} {editor.ColBoxMinY} {editor.ColBoxMaxY} {editor.IsCollisionBoxUpsideDown}",
            $"{panel.StaticPosition} {panel.StaticRotation} {panel.StaticScale} {editor.PositionX} {editor.PositionY} {editor.PositionZ}",
            $"{editor.Ambient} {editor.AmbientEnabled} {editor.AddLightEnabled} {editor.LightsEnabled} {editor.Lights.Count} {editor.Shatter} {editor.SoundEnabled} {editor.SoundIdIndex}",
            .. item.Lights.Select(static light => $"{light.Position} {light.Radius} {light.Intensity}"),
            string.Join(' ', item.Mesh.VertexPositions),
            string.Join(' ', item.Mesh.VertexNormals),
            string.Join(' ', item.Mesh.VertexColors)
        ];

        return string.Join(Environment.NewLine, lines);
    }

    private static void Run(Action<WadToolTestHost, StaticEditorWindowViewModel, PanelRenderingStaticEditor, StaticEditorWindow, InputWindow> body)
    {
        StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            var item = wad.Statics[new WadStaticId(5)];
            item.Mesh.LightingType = WadMeshLightingType.VertexColors;
            item.Lights = [new WadLight(new Vector3(100.0f, 512.0f, 0.0f), 3.0f, 0.25f)];
            item.VisibilityBox = new BoundingBox(new Vector3(-128, 0, -64), new Vector3(128, 768, 64));
            host.Wads.Destination = wad;

            var editor = new StaticEditorWindowViewModel(host.OpenEditor(item.Id), host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Editors, item);
            var view = new StaticEditorWindow { DataContext = editor };
            var panel = (PanelRenderingStaticEditor)typeof(StaticEditorWindow).GetField("_panel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

            using var window = new InputWindow(view, 1000.0, 765.0);

            body(host, editor, panel, view, window);
        }));
    }
}
