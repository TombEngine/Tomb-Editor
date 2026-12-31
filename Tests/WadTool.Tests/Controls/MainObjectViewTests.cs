#nullable enable

using Nickelony.Toolkit.Windowing;
using System.Numerics;
using TestSupport;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using WadTool.Controls;
using WadTool.Operations;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Controls;

/// <summary>What the 3D view of the main window shows while a dialog previews a change of the selected object, and where that dialog opens.</summary>
[TestClass]
[DoNotParallelize]
public sealed class MainObjectViewTests
{
    [TestMethod]
    public void OnlyTheNewestPreviewIsMade_AndTheEndShowsTheObjectAgain()
        => StaUiThread.Run(static () =>
        {
            var wad = WadFixture.Create();
            var wadObject = wad.Statics[new WadStaticId(5)];
            using var panel = new PanelRenderingMainPreview();
            var view = new MainObjectView(panel);
            view.ShowObject(wad, wadObject);
            var camera = panel.Camera;
            List<float> made = [];

            foreach (float factor in new[] { 2.0f, 3.0f, 4.0f })
                view.Show(() => Create(factor));

            Assert.AreSame(wadObject, panel.CurrentObject);
            InputWindow.Flush();
            CollectionAssert.AreEqual(new[] { 4.0f }, made);
            var preview = (WadStatic)panel.CurrentObject;
            Assert.AreEqual(wadObject.Mesh.VertexPositions[0] * 4.0f, preview.Mesh.VertexPositions[0]);

            view.Show(static () => null);
            InputWindow.Flush();
            Assert.AreSame(preview, panel.CurrentObject, "Without a new state the picture stays.");

            view.Show(() => Create(5.0f));
            view.End();
            InputWindow.Flush();
            Assert.AreSame(wadObject, panel.CurrentObject);
            Assert.AreEqual(1, made.Count, "What waits at the end is not made.");
            Assert.AreSame(camera, panel.Camera);

            IWadObject Create(float factor)
            {
                made.Add(factor);

                return WadModelResize.TryCreatePreview(wad, wadObject, new Vector3(factor))!;
            }
        });

    [TestMethod]
    public void TheCameraStaysWhenThePreviewedObjectChanges_ButFitsAnotherOne()
        => StaUiThread.Run(static () =>
        {
            var wad = WadFixture.Create();
            var wadObject = wad.Statics[new WadStaticId(5)];
            using var panel = new PanelRenderingMainPreview();
            var view = new MainObjectView(panel);
            view.ShowObject(wad, wadObject);
            var camera = panel.Camera;
            view.Show(() => WadModelResize.TryCreatePreview(wad, wadObject, new Vector3(2)));

            var resized = WadModelResize.Resize(wad, wadObject, new Vector3(2), true)!;
            view.ShowObject(wad, resized);
            Assert.AreSame(resized, panel.CurrentObject);
            Assert.AreSame(camera, panel.Camera);

            var other = wad.Statics[new WadStaticId(6)];
            view.ShowObject(wad, other);
            Assert.AreNotSame(camera, panel.Camera);

            view.Show(() => WadModelResize.TryCreatePreview(wad, wadObject, new Vector3(3)));
            InputWindow.Flush();
            Assert.AreSame(other, panel.CurrentObject, "A preview of an object that is no longer selected is not shown.");

            view.End();
            camera = panel.Camera;
            view.ShowObject(wad, other);
            Assert.AreNotSame(camera, panel.Camera, "Without a preview every change fits the camera, as before.");
        });

    [TestMethod]
    public void TheDummyMeshesShowTheSkin_AlsoInThePreview()
        => StaUiThread.Run(static () =>
        {
            var wad = WadFixture.Create();
            var skinId = new WadMoveableId(TrCatalog.GetMoveableSkin(wad.GameVersion, WadMoveableId.Lara.TypeId));
            Assert.AreNotEqual(WadMoveableId.Lara, skinId);

            var lara = CreateModel(WadMoveableId.Lara, static _ => 1.0f);
            var skin = CreateModel(skinId, static bone => 10.0f + bone);
            wad.Moveables[lara.Id] = lara;
            wad.Moveables[skinId] = skin;

            using var panel = new PanelRenderingMainPreview();
            var view = new MainObjectView(panel);
            view.ShowObject(wad, lara);
            AssertSkin(100.0f);

            view.Show(() => WadModelResize.TryCreatePreview(wad, lara, new Vector3(2)));
            InputWindow.Flush();
            AssertSkin(200.0f);

            view.End();
            AssertSkin(100.0f);

            void AssertSkin(float joint)
            {
                var shown = (WadMoveable)panel.CurrentObject!;

                Assert.AreEqual(joint, shown.Bones[1].Translation.Y);
                CollectionAssert.AreEqual(skin.Bones.ConvertAll(static bone => bone.Mesh.VertexPositions[0]), shown.Bones.ConvertAll(static bone => bone.Mesh.VertexPositions[0]), "The skin has a size of its own.");
            }

            static WadMoveable CreateModel(WadMoveableId id, Func<int, float> getSize)
            {
                var model = new WadMoveable(id);

                for (int i = 0; i < 3; i++)
                    model.Bones.Add(new WadBone { Name = "Bone" + i, Translation = new Vector3(0, i == 0 ? 0 : 100, 0), Mesh = new WadMesh { VertexPositions = [new Vector3(getSize(i)), Vector3.Zero, Vector3.UnitX] } });

                return model;
            }
        });

    [TestMethod]
    public void TheWindowOpensBesideTheView_OrWhereItCoversTheLeast()
    {
        var screen = new WindowBounds(0, 0, 1920, 1040);
        var window = new WindowBounds(700, 400, 360, 340);

        Assert.AreEqual(window with { X = 1308, Y = 100 }, WindowBesideView.Choose(new(500, 100, 800, 700), window, screen), "At the right.");
        Assert.AreEqual(window with { X = 432, Y = 100 }, WindowBesideView.Choose(new(800, 100, 1100, 700), window, screen), "At the left.");
        Assert.AreEqual(window with { X = 100, Y = 608 }, WindowBesideView.Choose(new(100, 100, 1700, 500), window, screen), "Below.");
        Assert.AreEqual(window with { X = 100, Y = 152 }, WindowBesideView.Choose(new(100, 500, 1700, 500), window, screen), "Above.");
        Assert.AreEqual(window with { X = 1560, Y = 100 }, WindowBesideView.Choose(new(200, 100, 1500, 900), window, screen), "Nowhere is room, and at the right it covers the least.");
        Assert.AreEqual(window with { X = 1308, Y = 700 }, WindowBesideView.Choose(new(500, 900, 800, 130), window, screen), "It stays on the screen.");
        Assert.AreEqual(window with { X = -1112, Y = 0 }, WindowBesideView.Choose(new(-1920, 0, 800, 700), window, new(-1920, 0, 1920, 1040)), "Also on a screen at the left.");
    }
}
