#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Numerics;
using TestSupport;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.StaticEditor;
using WadTool.Services;

namespace WadTool.Tests;

/// <summary>Exercises the static editor working copy, viewport transforms and commit behavior.</summary>
[TestClass]
[DoNotParallelize]
public class WadToolStaticEditorTests
{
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
            Assert.IsFalse(host.Tool.HasUnsavedChanges);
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
            Assert.IsTrue(host.Tool.HasUnsavedChanges);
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
                panel.StaticScale = 2.0f;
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

    private static StaticEditorWindowViewModel NewEditor(WadToolTestHost host, WadStatic original)
        => new(host.OpenEditor(original.Id), host.Tool, host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Editors, original);

    private static (Wad2 Wad, WadStatic Static) Arrange(WadToolTestHost host)
    {
        var wad = WadFixture.Create();
        var original = wad.Statics[new WadStaticId(5)];

        original.Lights.Clear();
        original.Lights.Add(new WadLight(new Vector3(1.0f, 2.0f, 3.0f), 4.0f, 0.5f));
        original.Lights.Add(new WadLight(new Vector3(4.0f, 5.0f, 6.0f), 8.0f, 0.25f));
        host.Tool.DestinationWad = wad;
        host.Tool.ToggleUnsavedChanges(false);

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
