#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.StaticEditor;
using WadTool.Services;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests;

/// <summary>Exercises the static editor working copy, viewport transforms and commit behavior.</summary>
[TestClass]
[DoNotParallelize]
public class WadToolStaticEditorTests
{
    private static readonly BoundingBox s_inGameOrder = new(new Vector3(-128, 768, -64), new Vector3(128, 0, 64));
    private static readonly BoundingBox s_upsideDown = new(new Vector3(-128, 0, -64), new Vector3(128, 768, 64));

    [TestMethod]
    public void CancelLeavesTheLightsOfTheObjectAsTheyWere()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var (_, original) = Arrange(host);
            var editor = NewEditor(host, original);

            Assert.AreNotSame(original.Lights, editor.WorkingStatic.Lights, "The working copy has a list of its own.");
            Assert.AreNotSame(original.Lights[0], editor.WorkingStatic.Lights[0], "And lights of its own.");

            Edit(editor.WorkingStatic);
            editor.CancelCommand.Execute(null);

            Assert.AreEqual(false, editor.DialogResult);
            AssertUntouched(original);
            Assert.IsFalse(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void SavePutsTheEditedLightsIntoTheWad_AndTheEditorNoLongerSharesThemWithIt()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var (wad, original) = Arrange(host);
            var editor = NewEditor(host, original);

            Edit(editor.WorkingStatic);
            editor.CommitToWad();

            var saved = wad.Statics[new WadStaticId(5)];

            Assert.AreEqual(true, editor.DialogResult);
            Assert.IsTrue(host.Wads.HasUnsavedChanges);
            Assert.AreEqual(2, saved.Lights.Count);
            Assert.AreEqual(0.9f, saved.Lights[0].Intensity);
            Assert.AreEqual(4.0f, saved.Lights[0].Radius);
            Assert.AreEqual(new Vector3(7.0f, 8.0f, 9.0f), saved.Lights[0].Position);
            AssertUntouched(original);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ScaledStaticKeepsThePreviewLightingAndNormalDirectionAfterSaving()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var (wad, original) = Arrange(host);
            original.Mesh = new WadMesh
            {
                LightingType = WadMeshLightingType.VertexColors,
                VertexPositions = [new Vector3(128, 0, 0), Vector3.Zero],
                VertexNormals = [Vector3.UnitX, Vector3.Zero],
                BoundingSphere = new(new Vector3(64, 0, 0), 80.0f)
            };
            original.AmbientLight = 0;
            original.Lights = [new WadLight(new Vector3(100, 512, 0), 1.0f, 1.0f)];
            var editor = NewEditor(host, original);
            using var panel = new PanelRenderingStaticEditor();
            editor.AttachPanel(panel);

            try
            {
                panel.StaticPosition = new Vector3(100, 0, 0);
                panel.StaticScale = new Vector3(2.0f);
                panel.StaticRotation = new Vector3(0, 0, MathF.PI / 2.0f);
                panel.UpdateLights();
                Assert.AreEqual(0.75f, panel.Static.Mesh.VertexColors[0].X, 0.0001f);
                editor.SaveCommand.Execute(null);

                var saved = wad.Statics[original.Id].Mesh;
                Assert.IsTrue(Vector3.Distance(new Vector3(100, 256, 0), saved.VertexPositions[0]) < 0.0001f);
                Assert.IsTrue(Vector3.Distance(Vector3.UnitY, saved.VertexNormals[0]) < 0.0001f);
                Assert.AreEqual(Vector3.Zero, saved.VertexNormals[1]);
                Assert.AreEqual(saved.CalculateBoundingBox(), saved.BoundingBox);
                Assert.IsTrue(Vector3.Distance(new Vector3(100, 128, 0), saved.BoundingSphere.Center) < 0.0001f);
                Assert.AreEqual(160.0f, saved.BoundingSphere.Radius);
                Assert.AreEqual(0.75f, saved.VertexColors[0].X, 0.0001f);
            }
            finally
            {
                editor.Detach();
            }
        });
    }

    [TestMethod]
    public void TheFieldsShowTheLowestAndTheHighestValue_AndABoxTypedInThatOrderHasItsTopInTheMinimum()
    {
        WithBoxes(s_inGameOrder, s_inGameOrder, (editor, saved) =>
        {
            Assert.AreEqual((0.0, 768.0), (editor.ColBoxMinY, editor.ColBoxMaxY));
            Assert.AreEqual((0.0, 768.0), (editor.VisBoxMinY, editor.VisBoxMaxY));

            editor.ColBoxMinY = 256;
            editor.ColBoxMaxY = 1024;
            editor.VisBoxMaxX = 512;
            editor.CommitToWad();

            Assert.AreEqual(new BoundingBox(new Vector3(-128, 1024, -64), new Vector3(128, 256, 64)), saved().CollisionBox);
            Assert.AreEqual(new BoundingBox(new Vector3(-128, 768, -64), new Vector3(512, 0, 64)), saved().VisibilityBox);
        });
    }

    [TestMethod]
    public void AMinimumTypedAboveTheMaximumStaysAsTypedUntilTheEditorIsAccepted_OnEveryAxis()
    {
        WithBoxes(s_inGameOrder, s_inGameOrder, (editor, saved) =>
        {
            editor.ColBoxMinY = 2048;
            editor.ColBoxMinX = 300;
            editor.VisBoxMaxZ = -500;

            Assert.AreEqual((2048.0, 768.0), (editor.ColBoxMinY, editor.ColBoxMaxY), "The user may be about to type the other field.");
            Assert.IsFalse(editor.IsCollisionBoxUpsideDown, "What is typed is put in order, so there is nothing to warn about.");

            editor.CommitToWad();

            Assert.AreEqual(new BoundingBox(new Vector3(128, 2048, -64), new Vector3(300, 768, 64)), saved().CollisionBox);
            Assert.AreEqual(new BoundingBox(new Vector3(-128, 768, -500), new Vector3(128, 0, -64)), saved().VisibilityBox);
        });
    }

    [TestMethod]
    public void ACalculatedBoxIsInOrder_AndAClearedOneIsEmpty_WithoutAWarning()
    {
        WithBoxes(s_upsideDown, s_upsideDown, (editor, saved) =>
        {
            editor.CalculateCollisionBoxCommand.Execute(null);
            editor.ClearVisibilityBoxCommand.Execute(null);

            Assert.AreEqual((false, false), (editor.IsCollisionBoxUpsideDown, editor.IsVisibilityBoxUpsideDown));

            BoundingBox expected = editor.WorkingStatic.Mesh.CalculateBoundingBox(Matrix4x4.Identity);
            editor.CommitToWad();

            Assert.AreEqual(expected, saved().CollisionBox);
            Assert.IsTrue(saved().CollisionBox.Minimum.Y > saved().CollisionBox.Maximum.Y);
            Assert.AreEqual(new BoundingBox(), saved().VisibilityBox);
        });
    }

    [TestMethod]
    public void ABoxStoredUpsideDownIsShownWithAWarning_AndStaysAsItIsWhenSomethingElseIsEdited()
    {
        WithBoxes(s_upsideDown, s_inGameOrder, (editor, saved) =>
        {
            Assert.AreEqual((true, false), (editor.IsCollisionBoxUpsideDown, editor.IsVisibilityBoxUpsideDown));
            Assert.AreEqual((0.0, 768.0), (editor.ColBoxMinY, editor.ColBoxMaxY), "The fields show the lowest value first here too.");

            bool shatter = !editor.Shatter;
            editor.Shatter = shatter;
            editor.VisBoxMinX = -300;
            editor.CommitToWad();

            Assert.AreEqual(s_upsideDown, saved().CollisionBox);
            Assert.AreEqual(shatter, saved().Shatter);
        });
    }

    [TestMethod]
    public void TheButtonOrAnEditOfItsFieldsPutsABoxThatIsStoredUpsideDownInOrder()
    {
        WithBoxes(s_upsideDown, s_upsideDown, (editor, saved) =>
        {
            editor.FixCollisionBoxCommand.Execute(null);
            editor.VisBoxMaxY = 800;

            Assert.AreEqual((false, false), (editor.IsCollisionBoxUpsideDown, editor.IsVisibilityBoxUpsideDown));

            editor.CommitToWad();

            Assert.AreEqual(s_inGameOrder, saved().CollisionBox);
            Assert.AreEqual(new BoundingBox(new Vector3(-128, 800, -64), new Vector3(128, 0, 64)), saved().VisibilityBox);
        });
    }

    [TestMethod]
    public void CancelLeavesAFixedAndATypedBoxOutOfTheWad()
    {
        WithBoxes(s_upsideDown, s_inGameOrder, (editor, saved) =>
        {
            editor.FixCollisionBoxCommand.Execute(null);
            editor.VisBoxMinY = 5000;

            using var answer = new MessageBoxAnswer("No");
            editor.CancelCommand.Execute(null);

            StringAssert.Contains(answer.Text, "unsaved changes");
            Assert.AreEqual(false, editor.DialogResult);
            Assert.AreEqual((s_upsideDown, s_inGameOrder), (saved().CollisionBox, saved().VisibilityBox));
        });
    }

    [TestMethod]
    public void ClosingWithAnEditSavesWhenTheUserSaysYes_AndStaysOpenOnCancel()
    {
        WithBoxes(s_inGameOrder, s_inGameOrder, (editor, saved) =>
        {
            Edit(editor.WorkingStatic);

            using (new MessageBoxAnswer("Cancel"))
                Assert.IsFalse(editor.CanClose());

            Assert.IsNull(editor.DialogResult);
            Assert.AreEqual(0.5f, saved().Lights[0].Intensity);

            using (new MessageBoxAnswer("Yes"))
                Assert.IsTrue(editor.CanClose());

            Assert.AreEqual(true, editor.DialogResult);
            Assert.AreEqual(0.9f, saved().Lights[0].Intensity);
        });
    }

    [TestMethod]
    public void ClosingWithoutAnEdit_OrWithOneThatWasTakenBack_AsksNothing()
    {
        WithBoxes(s_inGameOrder, s_inGameOrder, (editor, _) =>
        {
            editor.ColBoxMinY = 256;
            editor.ColBoxMinY = 0;

            // A box would stay open and wait for an answer; Cancel would keep the editor open.
            using var answer = new MessageBoxAnswer("Cancel");

            Assert.IsTrue(editor.CanClose());
            Assert.IsNull(answer.Text);
        });
    }

    // The editor over a static with the two boxes, and the static of the wad.
    private static void WithBoxes(BoundingBox collision, BoundingBox visibility, Action<StaticEditorWindowViewModel, Func<WadStatic>> body)
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var (wad, original) = Arrange(host);
            original.CollisionBox = collision;
            original.VisibilityBox = visibility;
            var editor = NewEditor(host, original);
            editor.LoadFields();

            body(editor, () => wad.Statics[original.Id]);
        });
    }

    private static StaticEditorWindowViewModel NewEditor(WadToolTestHost host, WadStatic original)
        => new(host.OpenEditor(original.Id), host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Editors, original);

    private static (Wad2 Wad, WadStatic Static) Arrange(WadToolTestHost host)
    {
        var wad = WadFixture.Create();
        var original = wad.Statics[new WadStaticId(5)];

        original.Lights.Clear();
        original.Lights.Add(new WadLight(new Vector3(1.0f, 2.0f, 3.0f), 4.0f, 0.5f));
        original.Lights.Add(new WadLight(new Vector3(4.0f, 5.0f, 6.0f), 8.0f, 0.25f));
        host.Wads.Destination = wad;
        host.Wads.MarkSaved();

        return (wad, original);
    }

    // What the light dialogs do to the working copy: change a light in place, remove one and add one.
    private static void Edit(WadStatic working)
    {
        working.Lights[0].Intensity = 0.9f;
        working.Lights[0].Position = new Vector3(7.0f, 8.0f, 9.0f);
        working.Lights.RemoveAt(1);
        working.Lights.Add(new WadLight(Vector3.One, 1.0f, 1.0f));
    }

    private static void AssertUntouched(WadStatic original)
    {
        Assert.AreEqual(2, original.Lights.Count);
        Assert.AreEqual(0.5f, original.Lights[0].Intensity);
        Assert.AreEqual(4.0f, original.Lights[0].Radius);
        Assert.AreEqual(new Vector3(1.0f, 2.0f, 3.0f), original.Lights[0].Position);
        Assert.AreEqual(0.25f, original.Lights[1].Intensity);
    }
}
