using System.Numerics;
using TestSupport;
using TombEditor.Controls;
using TombEditor.Documents;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombEditor.Texturing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.WPF.Controls;

namespace TombEditor.Tests.Texturing;

/// <summary>
/// The group tools give each face a part of a texture, with the whole texture as its parent area, which makes the part play the animation of the texture. The part keeps that area when it is picked
/// from the face and painted on others, and loses it when something else is selected on the texture map.
/// </summary>
[TestClass]
[DoNotParallelize]
public class PickedTexturePartTests
{
    private static readonly Rectangle2 s_frame = new(64.0f, 0.0f, 128.0f, 64.0f);
    private static readonly VectorInt2 s_grouped = new(2, 2);
    private static readonly VectorInt2 s_painted = new(5, 5);

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void APartThatIsPickedAndPainted_PlaysTheAnimation(TRVersion.Game version)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            Workspace workspace = rig.Workspace;
            Room room = workspace.Room;

            workspace.Level.Settings.GameVersion = version;
            PickGroupedPart(workspace);
            Assert.AreEqual(room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor), workspace.Picks.Texture);

            Assert.IsTrue(workspace.Get<FaceTexturing>().ApplyTexture(room, s_painted, SectorFace.Floor, workspace.Picks.Texture));

            TextureArea painted = room.Sectors[5, 5].GetFaceTexture(SectorFace.Floor);

            Assert.AreEqual(room.Sectors[2, 2].GetFaceTexture(SectorFace.Floor), painted);
            Assert.AreEqual(3, CountAnimatedFrames(workspace.Level, painted), "The face plays the three frames.");

            // The keys that turn and mirror the selected texture, and the Fill tool.
            workspace.Picks.SelectTexture(SelectedTextureEdits.Mirror(SelectedTextureEdits.Rotate(workspace.Picks.Texture)));
            workspace.Get<FaceTexturing>().TexturizeAll(room, new SectorSelection { Region = new RectangleInt2(6, 6, 7, 7) }, workspace.Picks.Texture, SectorFaceType.Floor);

            TextureArea filled = room.Sectors[7, 7].GetFaceTexture(SectorFace.Floor);

            Assert.AreEqual(s_frame.Start, filled.ParentArea.Start);
            Assert.AreEqual(s_frame.End, filled.ParentArea.End);
            Assert.AreEqual(3, CountAnimatedFrames(workspace.Level, filled));
        });

    [TestMethod]
    public void AParentAreaThatIsNotAroundTheTexture_IsNotPainted()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            Workspace workspace = rig.Workspace;

            PickGroupedPart(workspace);

            TextureArea texture = workspace.Picks.Texture;
            texture.ParentArea = new Rectangle2(128.0f, 0.0f, 192.0f, 64.0f);
            workspace.Get<FaceTexturing>().ApplyTexture(workspace.Room, s_painted, SectorFace.Floor, texture);

            Assert.IsTrue(workspace.Room.Sectors[5, 5].GetFaceTexture(SectorFace.Floor).ParentArea.IsZero);
        });

    [TestMethod]
    [DataRow(false, DisplayName = "A new rectangle")]
    [DataRow(true, DisplayName = "A corner that is dragged")]
    public void ANewSelectionOnTheMap_HasNoParentArea(bool isCornerDrag)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            Workspace workspace = rig.Workspace;

            PickGroupedPart(workspace);

            TextureArea selected = Select(new WpfTextureMapView().Reading(workspace), workspace.Picks.Texture, isCornerDrag);

            Assert.IsTrue(selected.ParentArea.IsZero);

            workspace.Picks.SelectTexture(selected);
            workspace.Get<FaceTexturing>().ApplyTexture(workspace.Room, s_painted, SectorFace.Floor, workspace.Picks.Texture);
            Assert.IsTrue(workspace.Room.Sectors[5, 5].GetFaceTexture(SectorFace.Floor).ParentArea.IsZero);
        });

    [TestMethod]
    [DataRow(false, DisplayName = "A new rectangle")]
    [DataRow(true, DisplayName = "A corner that is dragged")]
    public void AMapOfAMesh_KeepsTheParentArea(bool isCornerDrag)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();

            PickGroupedPart(rig.Workspace);

            TextureArea before = rig.Workspace.Picks.Texture;
            TextureArea after = Select(new MeshTextureMap(), before, isCornerDrag);

            Assert.AreEqual(before.ParentArea.Start, after.ParentArea.Start);
            Assert.AreEqual(before.ParentArea.End, after.ParentArea.End);
        });

    // Spreads the second frame of an animation over four floors and picks the part of the first one.
    private static void PickGroupedPart(Workspace workspace)
    {
        LevelSettings settings = workspace.Level.Settings;
        var texture = new PictureTexture(settings);
        var set = new AnimatedTextureSet { Name = "Frames", AnimationType = AnimatedTextureAnimationType.Frames, Fps = 6.0f };

        for (int i = 0; i < 3; i++)
        {
            TextureArea frame = Quad(texture, new Rectangle2(i * 64.0f, 0.0f, (i + 1) * 64.0f, 64.0f));

            set.Frames.Add(new AnimatedTextureFrame { Texture = texture, TexCoord0 = frame.TexCoord0, TexCoord1 = frame.TexCoord1, TexCoord2 = frame.TexCoord2, TexCoord3 = frame.TexCoord3 });
        }

        settings.Textures.Add(texture);
        settings.AnimatedTextureSets.Add(set);
        workspace.Document.AnnounceLoadedTexturesChange(texture, watchFiles: false);

        var group = new SectorSelection { Region = new RectangleInt2(2, 2, 3, 3) };

        workspace.Get<FaceTexturing>().TexturizeGroup(workspace.Room, group, group, Quad(texture, s_frame), SectorFace.Floor, subdivideWalls: false, unifyHeight: false);
        workspace.Get<FaceTextureClicks>().Pick(workspace.Room, s_grouped, SectorFace.Floor);

        Assert.AreSame(texture, workspace.Picks.Texture.Texture);
        Assert.AreEqual(s_frame.Start, workspace.Picks.Texture.ParentArea.Start);
    }

    private static TextureArea Quad(Texture texture, Rectangle2 area)
        => new() { Texture = texture, TexCoord0 = area.BottomLeft, TexCoord1 = area.TopLeft, TexCoord2 = area.TopRight, TexCoord3 = area.BottomRight };

    // Shows a texture on a map and selects something else on it with the mouse: a tile, or a selection with one corner moved.
    private static TextureArea Select(TextureMapBase map, TextureArea texture, bool isCornerDrag)
    {
        using var view = new ShownView(map, width: 500.0, height: 500.0);

        map.ShowTexture(texture);
        map.ViewScale = 4.0f;
        ShownView.Pump();

        Vector2 corner = texture.GetRect().End;

        if (isCornerDrag)
            WindowMouse.Drag(map, map.ToVisualCoord(corner), map.ToVisualCoord(corner + new Vector2(16.0f)));
        else
            WindowMouse.Click(map, map.ToVisualCoord(corner + new Vector2(16.0f)));

        Assert.IsTrue(map.SelectedTexture != texture, "The mouse selects something else.");

        TextureArea sameParent = map.SelectedTexture;
        sameParent.ParentArea = texture.ParentArea;
        Assert.IsTrue(sameParent != texture, "The corners are other ones.");

        return map.SelectedTexture;
    }

    // Gives the texture of a floor to the texture manager that packs the textures of the level, and counts the frames that it plays.
    private static int CountAnimatedFrames(Level level, TextureArea texture)
    {
        var reporter = new ProgressReporterSimple();

        if (level.Settings.GameVersion == TRVersion.Game.TombEngine)
        {
            var manager = new TombEngineTexInfoManager(level, reporter, 512);

            _ = manager.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, IsForTriangle: false));
            manager.LayOutAllData();

            return manager.AnimatedTextures.Sum(static set => set.Value.Count);
        }

        var classicManager = new TexInfoManager(level, reporter, 256);

        _ = classicManager.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, IsForTriangle: false));
        classicManager.LayOutAllData();

        return classicManager.AnimatedTextures.Sum(static set => set.Value.Count);
    }

    private sealed class PictureTexture : LevelTexture
    {
        public PictureTexture(LevelSettings settings)
            : base(settings, "animated.png")
        {
            Image = TexturePictures.ColoredTiles(256, 256, 16, seed: 5);
            LoadException = null;
        }
    }

    // A map that changes nothing of the shared one, as the map of the mesh editor of WadTool.
    private sealed class MeshTextureMap : TextureMapBase
    {
        protected override float TileSelectionSize => 32.0f;
        protected override bool ResetAttributesOnNewSelection => false;
        protected override bool MouseWheelMovesTheTextureInsteadOfZooming => false;
        protected override float NavigationSpeedKeyMove => 100.0f;
        protected override float NavigationSpeedKeyZoom => 0.15f;
        protected override float NavigationSpeedMouseZoom => 0.002f;
        protected override float NavigationSpeedMouseWheelZoom => 0.0003f;
        protected override float NavigationMaxZoom => 2000.0f;
        protected override float NavigationMinZoom => 0.5f;
        protected override bool DrawSelectionDirectionIndicators => false;
    }
}
