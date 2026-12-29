using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.View;
using TombEditor.Documents;
using TombEditor.FlybyCameras;
using TombEditor.Rooms;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Surfaces;
using TombEditor.Viewport;
using TombLib;
using TombLib.Graphics;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

[TestClass]
public sealed class LevelViewportTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void WindowTitleReflectsTheRunningDeviceAfterASettingsChange()
    {
        WithViewport((rig, panel, _) =>
        {
            PumpViewport(panel);
            string active = ViewportDevice.TitleSuffix;
            Assert.IsFalse(string.IsNullOrEmpty(active));

            if (Environment.GetEnvironmentVariable("TOMBEDITOR_RHI") is { } requested && requested is "DX11" or "OpenGL" or "Vulkan")
                Assert.AreEqual($" [{requested}]", active);

            Assert.IsTrue(ViewportDevice.Options.Any(option => active == $" [{option}]"));

            rig.Workspace.Settings.SetAsync(ViewportSettings.Backend, active == " [DX11]" ? "Vulkan" : "DX11").Wait();

            if (rig.Workspace.Document.HasUnsavedChanges)
                rig.Workspace.Document.MarkSaved();
            else
                rig.Workspace.Document.MarkChanged();

            StringAssert.Contains(rig.Window.Title, active);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void PickingFollowsTheRenderedCameraWhenTheViewportWidens()
    {
        WithViewport((rig, panel, window) =>
        {
            var narrow = SampleCamera(panel);
            bool original = rig.Workspace.Settings.Get(ViewportSettings.Antialias);
            rig.Workspace.Settings.SetAsync(ViewportSettings.Antialias, !original).Wait();
            Assert.AreEqual(narrow, SampleCamera(panel), 0.0001f);
            rig.Workspace.Settings.SetAsync(ViewportSettings.Antialias, original).Wait();
            window.Width = 640;
            var wide = SampleCamera(panel);
            Assert.IsTrue(wide < narrow, "A wider viewport must widen the picking cone.");
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(true)]
    [DataRow(false)]
    public void VolumeSelectionFollowsItsOwnVisibilityToggle(bool useSprites)
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            workspace.Level.Settings.GameVersion = TRVersion.Game.TombEngine;
            workspace.Settings.SetAsync(ViewportSettings.UseSpritesForServiceObjects, useSprites).Wait();
            var room = workspace.Room;
            var volume = new BoxVolumeInstance { Position = room.GetLocalCenter() };
            room.AddObject(workspace.Level, volume);
            panel.Camera = new ArcBallCamera(volume.WorldPosition, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
            var marker = new CameraInstance { Position = Vector3.Lerp(volume.WorldPosition, panel.Camera.GetPosition(), 0.3f) - room.WorldPos };
            room.AddObject(workspace.Level, marker);

            panel.ShowOtherObjects = false;
            panel.ShowVolumes = true;
            workspace.Selection.SelectObject(null);
            SampleCamera(panel);
            ClickCenter(panel);
            Assert.AreSame(volume, workspace.Selection.Object);

            workspace.Selection.SelectObject(null);
            panel.ShowOtherObjects = true;
            panel.ShowVolumes = false;
            SampleCamera(panel);
            ClickCenter(panel);
            Assert.AreSame(marker, workspace.Selection.Object);

            workspace.Selection.SelectObject(null);
            panel.ShowOtherObjects = false;
            SampleCamera(panel);
            ClickCenter(panel);
            Assert.IsNull(workspace.Selection.Object);

            // The game has no volumes, so this one can only be deleted.
            workspace.Level.Settings.GameVersion = TRVersion.Game.TR4;
            SampleCamera(panel);
            ClickCenter(panel);
            Assert.AreSame(volume, workspace.Selection.Object);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void PlacementPicksTheDisplayedFloorOfAHiddenSelectedRoom()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            var room = workspace.Room;
            room.Properties.Hidden = true;
            room.BuildGeometry();
            panel.DisablePickingForHiddenRooms = true;
            workspace.Settings.SetAsync(ViewportSettings.SelectObjectsInAnyRoom, false).Wait();
            var floor = room.GetFloorMidpointPosition(2, 3);
            panel.Camera = new ArcBallCamera(room.WorldPos + floor, 1.2f, 0, -1.57f, 1.57f, 800, 10, 100000, 1);
            var camera = new CameraInstance();
            workspace.Modes.SetAction(new EditorActionPlace(false, (_, _) => camera));
            SampleCamera(panel);
            ClickCenter(panel);

            Assert.AreSame(room, camera.Room);
            Assert.AreEqual(floor, camera.Position);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(false)]
    [DataRow(true)]
    public void TransparentLightIconCornersLeaveTheCameraBehindSelectable(bool bilinear)
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            workspace.Settings.SetAsync(ViewportSettings.UseSpritesForServiceObjects, true).Wait();
            var room = workspace.Room;
            var camera = new CameraInstance { Position = room.GetLocalCenter() };
            var light = new LightInstance(LightType.Point) { Position = camera.Position };
            room.AddObject(workspace.Level, camera);
            room.AddObject(workspace.Level, light);
            panel.ShowOtherObjects = true;
            panel.BilinearFilter = bilinear;
            panel.Camera = new ArcBallCamera(camera.WorldPosition, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
            workspace.Selection.SelectObject(null);
            SampleCamera(panel);

            var size = panel.ClientSize;
            int offset = (int)Math.Round(size.Height * 0.125);
            nint point = ((size.Height / 2 + offset) << 16) | (size.Width / 2 + offset);
            SendMessage(panel.Handle, 0x0201, 1, point);
            SendMessage(panel.Handle, 0x0202, 0, point);
            Assert.AreSame(camera, workspace.Selection.Object);

            workspace.Selection.SelectObject(null);
            SampleCamera(panel);
            ClickCenter(panel);
            Assert.AreSame(light, workspace.Selection.Object);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ClickingOverlappingServiceIconsPicksTheLastDrawnCamera()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            workspace.Settings.SetAsync(ViewportSettings.UseSpritesForServiceObjects, true).Wait();
            var room = workspace.Room;
            var first = new FlybyCameraInstance { Position = room.GetLocalCenter(), Sequence = 1 };
            var last = new FlybyCameraInstance { Position = first.Position, Sequence = 2 };
            room.AddObject(workspace.Level, first);
            room.AddObject(workspace.Level, last);
            panel.ShowOtherObjects = true;
            panel.Camera = new ArcBallCamera(first.WorldPosition, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
            workspace.Selection.SelectObject(null);
            SampleCamera(panel);
            ClickCenter(panel);
            Assert.AreSame(last, workspace.Selection.Object);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void PickingAcrossRoomsIgnoresMarkersInCulledRooms()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            var room = workspace.Room;
            var other = new Room(workspace.Level, room.NumXSectors, room.NumZSectors, Vector3.One)
            {
                Position = new VectorInt3(100, 0, 0)
            };
            workspace.Level.Rooms[1] = other;
            var target = new CameraInstance { Position = room.GetLocalCenter() };
            room.AddObject(workspace.Level, target);
            panel.Camera = new ArcBallCamera(target.WorldPosition, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
            var position = Vector3.Lerp(target.WorldPosition, panel.Camera.GetPosition(), 0.4f);
            var closer = new CameraInstance { Position = position - other.WorldPos };
            other.AddObject(workspace.Level, closer);
            other.BuildGeometry();
            workspace.Document.AnnounceRoomListChange();
            panel.ShowAllRooms = true;
            panel.ShowOtherObjects = true;

            void Check(bool anyRoom, CameraInstance expected)
            {
                workspace.Selection.SelectObject(null);
                workspace.Settings.SetAsync(ViewportSettings.SelectObjectsInAnyRoom, anyRoom).Wait();
                SampleCamera(panel);
                ClickCenter(panel);
                Assert.AreSame(expected, workspace.Selection.Object);
            }

            Check(true, target);
            other.Position = room.Position;
            closer.Position = position - other.WorldPos;
            workspace.Document.AnnounceRoomPositionChange(other);
            Check(false, target);
            Check(true, closer);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void OverlappingSpritesPickTheLastVisibleTexelAtEqualDepth()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            var settings = workspace.Level.Settings;
            settings.GameVersion = TRVersion.Game.TR2;
            var wad = new Wad2 { GameVersion = settings.GameVersion };
            var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));
            var alignment = new RectangleInt2(-128, -128, 128, 128);
            var image = ImageC.CreateNew(3, 1);
            image.SetPixel(0, 0, 0, 255, 0, 255);
            image.SetPixel(1, 0, 0, 255, 0, 0);
            image.SetPixel(2, 0, 0, 255, 0, 255);
            sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(ImageC.Red), Alignment = alignment });
            sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(image), Alignment = alignment });
            wad.SpriteSequences.Add(sequence.Id, sequence);
            settings.Wads.Insert(0, InMemoryWad.Create(wad));
            workspace.Document.AnnounceLoadedWadsChange(false);

            var room = workspace.Room;
            var bottom = new SpriteInstance { Sequence = 1, Position = room.GetLocalCenter() };
            var top = new SpriteInstance { Sequence = 1, Frame = 1, Position = bottom.Position };
            room.AddObject(workspace.Level, bottom);
            room.AddObject(workspace.Level, top);
            panel.ShowOtherObjects = true;

            void Check(float offset, bool bilinear, SpriteInstance expected)
            {
                workspace.Selection.SelectObject(null);
                panel.BilinearFilter = bilinear;
                panel.Camera = new ArcBallCamera(bottom.WorldPosition + Vector3.UnitX * offset, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
                SampleCamera(panel);
                ClickCenter(panel);
                Assert.AreSame(expected, workspace.Selection.Object);
            }

            Check(0.0f, false, bottom);
            Check(100.0f, false, top);
            Check(24.0f, false, bottom);
            workspace.Selection.SelectObject(null);
            SampleCamera(panel);
            panel.BilinearFilter = true;
            ClickCenter(panel);
            Assert.AreSame(bottom, workspace.Selection.Object);
            Check(24.0f, true, top);

            // The later room in the level array is farther away and painted first.
            var farther = new Room(workspace.Level, room.NumXSectors + 4, room.NumZSectors, Vector3.One)
            {
                Position = room.Position
            };
            workspace.Level.Rooms[1] = farther;
            var behind = new SpriteInstance { Sequence = 1, Position = bottom.Position };
            farther.AddObject(workspace.Level, behind);
            farther.BuildGeometry();
            workspace.Document.AnnounceRoomListChange();
            workspace.Settings.SetAsync(ViewportSettings.SelectObjectsInAnyRoom, true).Wait();
            panel.ShowAllRooms = true;
            Check(0.0f, false, bottom);

            // An outlying sprite in a culled room cannot occlude a displayed sprite.
            farther.Position = new VectorInt3(100, 0, 0);
            behind.Position = Vector3.Lerp(bottom.WorldPosition, panel.Camera.GetPosition(), 0.25f) - farther.WorldPos;
            workspace.Document.AnnounceRoomPositionChange(farther);
            Check(0.0f, false, bottom);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(true)]
    [DataRow(false)]
    public void ASpriteWithoutAPictureIsPickedLikeAMissingMoveable(bool icons)
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            workspace.Level.Settings.GameVersion = TRVersion.Game.TR2;
            rig.Workspace.Settings.SetAsync(ViewportSettings.UseSpritesForServiceObjects, icons).Wait();
            var room = workspace.Room;
            PositionBasedObjectInstance[] objects =
            [
                new SpriteInstance { Sequence = 99, Position = room.GetLocalCenter() },
                new MoveableInstance { WadObjectId = new WadMoveableId(9999), Position = room.GetLocalCenter() }
            ];

            foreach (PositionBasedObjectInstance instance in objects)
            {
                room.AddObject(workspace.Level, instance);
                panel.ShowOtherObjects = true;
                panel.ShowMoveables = true;

                foreach ((float offset, bool hit) in new[] { (0.0f, true), (900.0f, false) })
                {
                    workspace.Selection.SelectObject(null);
                    panel.Camera = new ArcBallCamera(instance.WorldPosition + Vector3.UnitX * offset, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
                    SampleCamera(panel);
                    ClickCenter(panel);
                    Assert.AreEqual(hit, workspace.Selection.Object == instance, $"{instance.GetType().Name}, {offset}");
                }

                workspace.Selection.SelectObject(null);
                room.RemoveObject(workspace.Level, instance);
            }
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void SpritePickingRequiresAPackedFrameAndUsesTheDisplayedCamera()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            var settings = workspace.Level.Settings;
            settings.GameVersion = TRVersion.Game.TR2;
            var wad = new Wad2 { GameVersion = settings.GameVersion };
            var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));
            sequence.Sprites.Add(new WadSprite
            {
                Texture = new WadTexture(ImageC.Red),
                Alignment = new RectangleInt2(-128, -128, 128, 128)
            });
            sequence.Sprites.Add(new WadSprite { Alignment = sequence.Sprites[0].Alignment });
            wad.SpriteSequences.Add(sequence.Id, sequence);
            settings.Wads.Insert(0, InMemoryWad.Create(wad));
            workspace.Document.AnnounceLoadedWadsChange(false);

            var room = workspace.Room;
            var sprite = new SpriteInstance { Sequence = 1, Position = room.GetLocalCenter() };
            room.AddObject(workspace.Level, sprite);
            workspace.Selection.SelectObject(null);
            panel.ShowOtherObjects = true;
            var target = sprite.WorldPosition + Vector3.UnitX * 80;
            panel.Camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
            SampleCamera(panel);

            sprite.Frame = 1;
            panel.Invalidate();
            ClickCenter(panel);
            Assert.AreSame(sprite, workspace.Selection.Object);

            workspace.Selection.SelectObject(null);
            SampleCamera(panel);
            sprite.Frame = 0;
            panel.Invalidate();
            ClickCenter(panel);
            Assert.AreNotSame(sprite, workspace.Selection.Object);

            SampleCamera(panel);

            // The displayed sprite must remain pickable while a room visibility change awaits redraw.
            panel.DisablePickingForHiddenRooms = !panel.DisablePickingForHiddenRooms;
            ClickCenter(panel);
            Assert.AreSame(sprite, workspace.Selection.Object);

            workspace.Selection.SelectObject(null);
            SampleCamera(panel);
            panel.Camera.MoveCameraLinear(Vector3.UnitX * 4096);
            panel.Invalidate();
            ClickCenter(panel);
            Assert.AreSame(sprite, workspace.Selection.Object);

            workspace.Selection.SelectObject(null);
            SampleCamera(panel);
            ClickCenter(panel);
            Assert.AreNotSame(sprite, workspace.Selection.Object);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(768.0f)]
    [DataRow(2048.0f)]
    public void GhostPickingUsesTheVisibleMarkerBounds(float distance)
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            var ghost = rig.Handles.Ghost;
            panel.ShowGhostBlocks = true;
            panel.ShowOtherObjects = false;
            workspace.Selection.SelectObject(null);

            // Aim between the edge of the solid cube and the wider billboard.
            var target = ghost.Center(true) + Vector3.UnitX * 160.0f;
            panel.Camera = new ArcBallCamera(target, 0.9f, 0, -1.57f, 1.57f, distance, 10, 100000, 1);
            workspace.Settings.SetAsync(ViewportSettings.UseSpritesForServiceObjects, false).Wait();
            SampleCamera(panel);
            ClickCenter(panel);
            Assert.IsNull(workspace.Selection.Object);

            workspace.Settings.SetAsync(ViewportSettings.UseSpritesForServiceObjects, true).Wait();
            SampleCamera(panel);
            ClickCenter(panel);
            Assert.AreSame(ghost, workspace.Selection.Object);

            workspace.Selection.SelectObject(null);
            var room = ghost.Room;
            room.RemoveObject(workspace.Level, ghost);
            workspace.Document.AnnounceObjectChange(ghost, ObjectChangeType.Remove, room);
            ClickCenter(panel);
            Assert.IsNull(workspace.Selection.Object);

            room.AddObject(workspace.Level, ghost);
            workspace.Document.AnnounceObjectChange(ghost, ObjectChangeType.Add);
            ClickCenter(panel);
            Assert.AreSame(ghost, workspace.Selection.Object);
        });
    }

    [TestMethod]
    [DataRow(false, 12)]
    [DataRow(true, 6)]
    public void TheHandlesOfBothHalvesOfADiagonalOfAGhostBlockArePicked_AndAWallHalfHasNone(bool wall, int expected)
    {
        var level = Level.CreateSimpleLevel();
        var ghost = new GhostBlockInstance { SectorPosition = new VectorInt2(2, 2) };
        level.Rooms[0].AddObject(level, ghost);

        foreach (DiagonalSplit split in new[] { DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn })
        {
            var floorOffsets = new SectorSurface { DiagonalSplit = split };
            floorOffsets.SetHeight(split.GetApex(), 512);
            ghost.SetShape(floorOffsets, new SectorSurface { DiagonalSplit = split }, wall);
            int count = 0;

            foreach (bool floor in new[] { true, false })
            {
                foreach ((SectorEdge corner, SurfaceHalf half) in ghost.GetHandles(floor))
                {
                    Vector3 direction = floor ? -Vector3.UnitY : Vector3.UnitY;
                    var ray = new Ray(ghost.GetHandlePosition(floor, corner, half) - (direction * 200.0f), direction);

                    Assert.IsNotNull(LevelPanel.PickGhostBlockHandle(ghost, ray, float.PositiveInfinity));
                    Assert.AreEqual((floor, corner, half), (ghost.SelectedFloor, ghost.SelectedCorner, ghost.SelectedHalf), split.ToString());
                    count++;
                }
            }

            Assert.AreEqual(expected, count);
        }
    }

    [TestMethod]
    public void TheHandlesOfAGhostBlockOnADiagonalWallArePickedInTheOpenHalfOnly()
    {
        var level = Level.CreateSimpleLevel();
        var ghost = new GhostBlockInstance { SectorPosition = new VectorInt2(2, 2) };
        level.Rooms[0].AddObject(level, ghost);
        ghost.Sector.Type = SectorType.Wall;

        foreach (DiagonalSplit split in new[] { DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn, DiagonalSplit.None })
        {
            ghost.Sector.Floor.DiagonalSplit = ghost.Sector.Ceiling.DiagonalSplit = split;

            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            {
                foreach (bool floor in new[] { true, false })
                {
                    ghost.SelectedCorner = null;

                    // Up to the ceiling or down to the floor, from just before the handle.
                    Vector3 direction = floor ? -Vector3.UnitY : Vector3.UnitY;
                    var ray = new Ray(ghost.ControlPositions(floor)[(int)corner] - (direction * 200.0f), direction);
                    bool isHidden = split == DiagonalSplit.None || corner == split.GetMainCorner();
                    string message = split + " " + corner + " floor " + floor;

                    Assert.IsNull(LevelPanel.PickGhostBlockHandle(ghost, ray, nearest: 50.0f), message);
                    Assert.IsNull(ghost.SelectedCorner, message);

                    Assert.AreEqual(!isHidden, LevelPanel.PickGhostBlockHandle(ghost, ray, float.PositiveInfinity) is not null, message);
                    Assert.AreEqual(isHidden ? null : (SectorEdge?)corner, ghost.SelectedCorner, message);
                    Assert.IsTrue(isHidden || ghost.SelectedFloor == floor, message);
                }
            }
        }
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void RoomLabelsTrackEditedHeightsAndRoomMovementInBothDirectionModes()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            var room = workspace.Room;
            panel.ShowRoomNames = true;
            panel.ShowCardinalDirections = true;

            void VerifyLabels(bool legacy)
            {
                workspace.Settings.SetAsync(ViewportSettings.UseRoomEditorDirections, legacy).Wait();
                var center = room.WorldPos + room.GetLocalCenter();
                var labels = panel.BuildSceneLabels([room], out var _);
                Assert.AreEqual(center, labels.Single(label => label.Text == room.Name).WorldPosition);
                var edge = center + Vector3.UnitZ * (room.NumZSectors * Level.HalfSectorSizeUnit);
                Assert.AreEqual(edge, labels.Single(label => label.Text == (legacy ? "+Z (East)" : "+Z (North)")).WorldPosition);
            }

            VerifyLabels(false);
            var initialCenter = room.GetLocalCenter();
            room.Sectors[5, 5].Ceiling.XnZn = room.GetHighestCorner() + (int)Level.SectorSizeUnit;
            workspace.Document.AnnounceRoomGeometryChange(room);
            Assert.AreNotEqual(initialCenter, room.GetLocalCenter());
            VerifyLabels(true);

            room.Position += new VectorInt3(2, 256, -3);
            workspace.Document.AnnounceRoomPositionChange(room);
            VerifyLabels(false);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void MemoLabelsTrackEditsAndReplacementBetweenFrames()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            var memo = rig.Handles.Memo;
            var room = memo.Room;
            panel.ShowOtherObjects = true;
            workspace.Selection.SelectObject(null);

            string[] Labels() => panel.BuildSceneLabels([room], out var _)
                .Where(label => !label.ScreenSpace)
                .Select(label => label.Text).ToArray();

            CollectionAssert.Contains(Labels(), memo.Text);
            memo.AlwaysDisplay = false;
            CollectionAssert.DoesNotContain(Labels(), memo.Text);
            memo.Text = "Updated note";
            memo.AlwaysDisplay = true;
            CollectionAssert.Contains(Labels(), memo.Text);

            room.RemoveObject(workspace.Level, memo);
            workspace.Document.AnnounceObjectChange(memo, ObjectChangeType.Remove, room);
            var replacement = new MemoInstance { Position = memo.Position, Text = "Replacement note", AlwaysDisplay = true };
            room.AddObject(workspace.Level, replacement);
            workspace.Document.AnnounceObjectChange(replacement, ObjectChangeType.Add);
            var labels = Labels();
            CollectionAssert.DoesNotContain(labels, memo.Text);
            CollectionAssert.Contains(labels, replacement.Text);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void SelectionTagsAndHeightLinesFollowVisibleRoomsAndObjectCategories()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            var camera = rig.Handles.Camera;
            workspace.Selection.SelectObject(camera);
            panel.ShowOtherObjects = true;

            var labels = panel.BuildSceneLabels([camera.Room], out var line);
            Assert.IsTrue(labels.Any(label => !label.ScreenSpace && label.WorldPosition == camera.WorldPosition));
            Assert.AreEqual(camera.WorldPosition, line?.From);

            labels = panel.BuildSceneLabels([], out line);
            Assert.IsFalse(labels.Any(label => !label.ScreenSpace && label.WorldPosition == camera.WorldPosition));
            Assert.IsNull(line);

            panel.ShowOtherObjects = false;
            labels = panel.BuildSceneLabels([camera.Room], out line);
            Assert.IsFalse(labels.Any(label => !label.ScreenSpace && label.WorldPosition == camera.WorldPosition));
            Assert.IsNull(line);

            var memo = rig.Handles.Memo;
            workspace.Selection.SelectObject(memo);
            panel.ShowOtherObjects = true;
            labels = panel.BuildSceneLabels([memo.Room], out line);
            Assert.AreEqual(1, labels.Count(label => label.Text == memo.Text));
            Assert.IsNull(line);

            var ghost = rig.Handles.Ghost;
            workspace.Selection.SelectObject(ghost);
            panel.ShowOtherObjects = false;
            panel.ShowGhostBlocks = true;
            labels = panel.BuildSceneLabels([ghost.Room], out line);
            Assert.IsTrue(labels.Any(label => label.Text == ghost.InfoMessage()));
            Assert.IsNull(line);

            panel.ShowGhostBlocks = false;
            labels = panel.BuildSceneLabels([ghost.Room], out line);
            Assert.IsFalse(labels.Any(label => label.Text == ghost.InfoMessage()));
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void MissingStaticTagRequiresBothTheStaticLayerAndItsPlaceholder()
    {
        WithViewport((rig, panel, _) =>
        {
            var statue = rig.Handles.Statue;
            rig.Workspace.Selection.SelectObject(statue);
            Assert.IsNull(rig.Workspace.Level.Settings.WadTryGetStatic(statue.WadObjectId));

            void Check(bool statics, bool services, bool expected)
            {
                panel.ShowStatics = statics;
                panel.ShowOtherObjects = services;
                var labels = panel.BuildSceneLabels([statue.Room], out var line);
                Assert.AreEqual(expected, labels.Any(label => !label.ScreenSpace && label.WorldPosition == statue.WorldPosition));
                Assert.AreEqual(expected, line.HasValue);
            }

            Check(true, true, true);
            Check(false, true, false);
            Check(true, false, false);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ChangingSelectionDuringTranslationCannotMoveTheNextObjectOrCorruptUndo()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            var room = workspace.Room;
            var origin = room.GetLocalCenter();
            var first = new CameraInstance { Position = origin };
            var second = new CameraInstance { Position = origin + Vector3.UnitZ * 256.0f };
            room.AddObject(workspace.Level, first);
            room.AddObject(workspace.Level, second);
            workspace.Selection.SelectObject(first);
            workspace.Undo.ClearAll();
            panel.Camera = new ArcBallCamera(first.WorldPosition, 0, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
            SampleCamera(panel);

            var size = panel.ClientSize;
            float offset = workspace.Settings.Get(GizmoSettings.Size) * 1.13f;
            var tip = new Vector4(first.WorldPosition + Vector3.UnitX * offset, 1);
            var projected = Vector4.Transform(tip, panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));
            int x = (int)Math.Round((1.0f + projected.X / projected.W) * size.Width * 0.5f);
            int y = size.Height / 2;

            SendMessage(panel.Handle, 0x0200, 0, (y << 16) | x);
            SendMessage(panel.Handle, 0x0201, 1, (y << 16) | x);
            SendMessage(panel.Handle, 0x0200, 1, (y << 16) | (x + 25));
            var moved = first.Position;
            Assert.AreNotEqual(origin, moved);

            var otherPosition = second.Position;
            Assert.IsTrue(panel.Capture);
            workspace.Selection.SelectObject(second);
            Assert.IsFalse(panel.Capture);
            SendMessage(panel.Handle, 0x0200, 1, (y << 16) | (x + 50));
            SendMessage(panel.Handle, 0x0202, 0, (y << 16) | (x + 50));
            Assert.AreSame(second, workspace.Selection.Object);
            Assert.AreEqual(otherPosition, second.Position);
            Assert.AreEqual(moved, first.Position);

            workspace.Undo.Undo();
            Assert.AreEqual(origin, first.Position);
            Assert.AreEqual(otherPosition, second.Position);

            workspace.Undo.Redo();
            Assert.AreEqual(moved, first.Position);
            Assert.AreEqual(otherPosition, second.Position);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void DragsOfTheGizmoAndOfAShapeToolEditTheLevelThatIsOpen()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;

            // The view works on the first level, so whatever it keeps from there it keeps from now on.
            Room first = workspace.Room;
            CameraInstance firstCamera = DragGizmo(workspace, panel);
            DragRamp(workspace, panel);

            Vector3 firstPosition = firstCamera.Position;
            int firstHeight = FloorHeights(first);

            workspace.Open(Level.CreateSimpleLevel());

            Room second = workspace.Room;
            var changed = new List<Room>();

            workspace.Hear(change =>
            {
                if (change is RoomGeometryChangedMessage geometry)
                    changed.Add(geometry.Room);
            });

            CameraInstance camera = DragGizmo(workspace, panel);
            DragRamp(workspace, panel);

            Assert.IsTrue(changed.Count > 0 && changed.TrueForAll(room => room == second), "The view hears of the room that is dragged.");

            workspace.Undo.Undo();
            Assert.AreEqual(0, FloorHeights(second));

            workspace.Undo.Undo();
            Assert.AreEqual(second.GetLocalCenter(), camera.Position);

            Assert.AreEqual(firstPosition, firstCamera.Position);
            Assert.AreEqual(firstHeight, FloorHeights(first), "The first level is left alone.");
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(EditorMode.Geometry, EditorToolType.Selection)]
    [DataRow(EditorMode.Geometry, EditorToolType.Brush)]
    [DataRow(EditorMode.Geometry, EditorToolType.Drag)]
    [DataRow(EditorMode.Geometry, EditorToolType.PortalDigger)]
    [DataRow(EditorMode.FaceEdit, EditorToolType.Brush)]
    [DataRow(EditorMode.ObjectPlacement, EditorToolType.Pencil)]
    public void ADragOfTheGizmoLeavesTheToolBehindItAlone(EditorMode mode, EditorToolType tool)
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            Room room = workspace.Room;
            var camera = new CameraInstance { Position = room.GetLocalCenter() with { Y = 512.0f } };
            var sectors = new SectorSelection { Region = new RectangleInt2(1, 1, room.NumXSectors - 2, room.NumZSectors - 2) };

            room.AddObject(workspace.Level, camera);
            workspace.Modes.SwitchMode(mode);
            workspace.Modes.SelectTool(new EditorTool { Tool = tool });
            workspace.Picks.SelectTexture(new TextureArea { Texture = rig.Handles.Texture, TexCoord1 = new(16, 0), TexCoord2 = new(16, 16), TexCoord3 = new(0, 16) });
            workspace.Picks.ChooseItems([new WadStatic(new WadStaticId(3))]);
            workspace.Selection.SelectSectors(sectors);
            workspace.Selection.SelectObject(camera);
            workspace.Undo.ClearAll();
            panel.Camera = new ArcBallCamera(camera.WorldPosition, 0.9f, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
            panel.UpdateDisplayedCamera();
            panel.CollectVisibleRooms();

            Vector3 start = camera.Position;
            var size = panel.ClientSize;
            var tip = new Vector4(camera.WorldPosition + Vector3.UnitX * workspace.Settings.Get(GizmoSettings.Size) * 1.13f, 1);
            Vector4 projected = Vector4.Transform(tip, panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));
            int x = (int)Math.Round((1.0f + projected.X / projected.W) * size.Width * 0.5f);
            int y = (int)Math.Round((1.0f - projected.Y / projected.W) * size.Height * 0.5f);

            bool? isRunning = null;
            var listener = new object();
            IMessenger messenger = rig.Provider.GetRequiredService<IMessenger>();

            messenger.Register<ObjectChangedMessage>(listener, (_, _) => isRunning ??= panel.IsGestureRunning);
            Drag(panel, x, y, 25, -20);
            messenger.UnregisterAll(listener);
            Assert.IsTrue(isRunning, "The view tells that a gesture is running.");
            Assert.IsFalse(panel.IsGestureRunning);
            Assert.AreNotEqual(start.X, camera.Position.X);
            Assert.AreEqual(start with { X = camera.Position.X }, camera.Position);
            Assert.AreEqual(sectors, workspace.Selection.Sectors);
            Assert.AreSame(camera, workspace.Selection.Object);

            workspace.Undo.Undo();
            Assert.AreEqual(start, camera.Position);
            Assert.IsFalse(workspace.Undo.UndoPossible, "The tool did something too.");

            // Without the gizmo the same drag reaches the tool.
            workspace.Selection.SelectObject(null);
            Drag(panel, x, y, 25, -20);
            Assert.IsTrue(workspace.Undo.UndoPossible || workspace.Selection.Sectors != sectors);
        });
    }

    // Adds a camera in the middle of the selected room and drags it along X.
    private static CameraInstance DragGizmo(Workspace workspace, LevelPanel panel)
    {
        Room room = workspace.Room;
        var camera = new CameraInstance { Position = room.GetLocalCenter() };

        room.AddObject(workspace.Level, camera);
        workspace.Selection.SelectObject(camera);
        workspace.Undo.ClearAll();
        panel.Camera = new ArcBallCamera(camera.WorldPosition, 0, 0, -1.57f, 1.57f, 4096, 10, 100000, 1);
        SampleCamera(panel);

        var size = panel.ClientSize;
        var tip = new Vector4(camera.WorldPosition + Vector3.UnitX * workspace.Settings.Get(GizmoSettings.Size) * 1.13f, 1);
        Vector4 projected = Vector4.Transform(tip, panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));

        Drag(panel, (int)Math.Round((1.0f + projected.X / projected.W) * size.Width * 0.5f), size.Height / 2, 25, 0);
        Assert.AreNotEqual(room.GetLocalCenter(), camera.Position);

        return camera;
    }

    // Drags a ramp out of sectors in the middle of the floor of the selected room, seen from above.
    private static void DragRamp(Workspace workspace, LevelPanel panel)
    {
        Room room = workspace.Room;
        int before = FloorHeights(room);

        workspace.Selection.SelectObject(null);
        workspace.Modes.SwitchMode(EditorMode.Geometry);
        workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Ramp });
        workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(room.NumXSectors / 2 - 1, room.NumZSectors / 2 - 1, room.NumXSectors / 2 + 1, room.NumZSectors / 2 + 1), Arrow = ArrowType.EdgeN });
        panel.Camera = new ArcBallCamera(room.WorldPos + room.GetLocalCenter() with { Y = 0.0f }, 0.9f, 0, -1.57f, 1.57f, 8192, 10, 100000, 1);
        SampleCamera(panel);

        Drag(panel, panel.ClientSize.Width / 2, panel.ClientSize.Height / 2, 0, -60);
        Assert.AreNotEqual(before, FloorHeights(room));
    }

    private static void Drag(LevelPanel panel, int x, int y, int right, int down)
    {
        nint start = (y << 16) | x;

        SendMessage(panel.Handle, 0x0200, 0, start);
        SendMessage(panel.Handle, 0x0201, 1, start);
        SendMessage(panel.Handle, 0x0200, 1, ((y + down / 2) << 16) | (x + right / 2));
        SendMessage(panel.Handle, 0x0200, 1, ((y + down) << 16) | (x + right));
        SendMessage(panel.Handle, 0x0202, 0, ((y + down) << 16) | (x + right));
    }

    private static int FloorHeights(Room room)
        => room.Sectors.Cast<Sector>().Sum(static sector => sector.Floor.XnZp + sector.Floor.XpZp + sector.Floor.XpZn + sector.Floor.XnZn);

    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(false)]
    [DataRow(true)]
    public void MiddleButtonReleaseRebasesOrbitWhenTheLastMoveWasCoalesced(bool warp)
    {
        WithViewport((rig, panel, _) =>
        {
            rig.Workspace.Settings.SetAsync(ViewportSettings.CursorWarping, warp).Wait();
            nint start = (100 << 16) | 100;
            nint release = start + 40;
            float rotation = panel.Camera.RotationY;
            SendMessage(panel.Handle, 0x0204, 2, start);
            SendMessage(panel.Handle, 0x0207, 18, start);
            SendMessage(panel.Handle, 0x0208, 2, release);
            SendMessage(panel.Handle, 0x0200, 2, release);
            Assert.AreEqual(rotation, panel.Camera.RotationY);

            SendMessage(panel.Handle, 0x0200, 2, release + 12);
            Assert.AreNotEqual(rotation, panel.Camera.RotationY);
            SendMessage(panel.Handle, 0x0205, 0, release + 12);
            Assert.IsFalse(panel.Capture);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(false)]
    [DataRow(true)]
    public void SecondaryButtonDoesNotEndSectorSelectionWhileLeftRemainsDown(bool middle)
    {
        WithViewport((rig, panel, _) =>
        {
            var size = panel.ClientSize;
            nint start = ((size.Height / 2) << 16) | (size.Width / 2);
            nint end = start + 50;
            SendMessage(panel.Handle, 0x0201, 1, start);
            var selection = rig.Workspace.Selection.Sectors;
            Assert.IsTrue(selection.Valid);
            SendMessage(panel.Handle, middle ? 0x0207u : 0x0204u, middle ? 17 : 3, start);
            SendMessage(panel.Handle, middle ? 0x0208u : 0x0205u, 1, start);
            SendMessage(panel.Handle, 0x0200, 1, end);
            SendMessage(panel.Handle, 0x0202, 0, end);
            Assert.AreEqual(selection.Start, rig.Workspace.Selection.Sectors.Start);
            Assert.AreNotEqual(selection.End, rig.Workspace.Selection.Sectors.End);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void RightDragSwitchesBetweenPanZoomAndOrbitWithoutLosingCapture()
    {
        WithViewport((rig, panel, _) =>
        {
            rig.Workspace.Settings.SetAsync(ViewportSettings.CursorWarping, false).Wait();
            using var keys = new PostedKeys();
            var camera = panel.Camera;
            var target = camera.GetTarget();
            float distance = camera.Distance;
            float rotation = camera.RotationY;
            nint start = (100 << 16) | 100;
            nint pan = start + 24;
            nint zoom = pan + (16 << 16);
            nint orbit = zoom + 24;

            SendMessage(panel.Handle, 0x0204, 2, start);
            keys.Hold(shift: true);
            SendMessage(panel.Handle, 0x0200, 2 | 4, pan);
            Assert.AreNotEqual(target, camera.GetTarget());
            Assert.AreEqual(distance, camera.Distance);
            Assert.AreEqual(rotation, camera.RotationY);
            var panned = camera.GetTarget();

            keys.Hold(control: true);
            SendMessage(panel.Handle, 0x0200, 2 | 8, zoom);
            Assert.AreNotEqual(distance, camera.Distance);
            Assert.AreEqual(panned, camera.GetTarget());
            Assert.AreEqual(rotation, camera.RotationY);
            float zoomed = camera.Distance;

            keys.Hold();
            SendMessage(panel.Handle, 0x0200, 2, orbit);
            Assert.AreNotEqual(rotation, camera.RotationY);
            Assert.AreEqual(panned, camera.GetTarget());
            Assert.AreEqual(zoomed, camera.Distance);
            Assert.IsTrue(panel.Capture);

            SendMessage(panel.Handle, 0x0205, 0, orbit);
            Assert.IsFalse(panel.Capture);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ReleasingAnUnrelatedKeyPreservesNavigationUntilFocusMoves()
    {
        WithViewport((_, panel, _) =>
        {
            SampleCamera(panel);
            var initial = panel.Camera.GetPosition();
            SendMessage(panel.Handle, 0x0100, (nint)EditorKey.Left, 0);
            SendMessage(panel.Handle, 0x0101, (nint)EditorKey.ShiftKey, 0);
            PumpViewport(panel);
            var moved = panel.Camera.GetPosition();
            Assert.AreNotEqual(initial, moved);

            SendMessage(panel.Handle, 0x0008, 0, 0);
            SampleCamera(panel);
            Assert.AreEqual(moved, panel.Camera.GetPosition());

            SendMessage(panel.Handle, 0x0100, (nint)EditorKey.Right, 0);
            PumpViewport(panel);
            var resumed = panel.Camera.GetPosition();
            Assert.AreNotEqual(moved, resumed);
            SendMessage(panel.Handle, 0x0101, (nint)EditorKey.Right, 0);
            SampleCamera(panel);
            Assert.AreEqual(resumed, panel.Camera.GetPosition());
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ReleasingTheFirstDirectionContinuesWithTheHeldZoomKey()
    {
        WithViewport((_, panel, _) =>
        {
            SampleCamera(panel);
            float Distance() => Vector3.Distance(panel.Camera.GetPosition(), panel.Camera.GetTarget());

            float initial = Distance();
            SendMessage(panel.Handle, 0x0100, (nint)EditorKey.Left, 0);
            SendMessage(panel.Handle, 0x0100, (nint)EditorKey.PageDown, 0);
            SendMessage(panel.Handle, 0x0100, (nint)EditorKey.PageDown, 0x40000001);
            PumpViewport(panel);
            Assert.AreEqual(initial, Distance(), 0.1f);

            SendMessage(panel.Handle, 0x0101, (nint)EditorKey.Left, 0);
            PumpViewport(panel);
            float zoomed = Distance();
            Assert.IsTrue(zoomed > initial);

            SendMessage(panel.Handle, 0x0101, (nint)EditorKey.PageDown, 0);
            SampleCamera(panel);
            Assert.AreEqual(zoomed, Distance());
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void DisablingTheViewportStopsNavigationAndDiscardsPendingInput()
    {
        WithViewport((_, panel, _) =>
        {
            SampleCamera(panel);
            nint point = (100 << 16) | 100;
            SendMessage(panel.Handle, 0x0204, 2, point);
            Assert.IsTrue(panel.Capture);
            SendMessage(panel.Handle, 0x0100, (nint)EditorKey.Left, 0);
            var position = panel.Camera.GetPosition();

            panel.IsEnabled = false;
            Assert.IsFalse(panel.Capture);
            SendMessage(panel.Handle, 0x0200, 2, point + 24);
            SendMessage(panel.Handle, 0x0205, 0, point + 24);
            SendMessage(panel.Handle, 0x0100, (nint)EditorKey.Right, 0);
            PumpViewport(panel);
            panel.IsEnabled = true;
            PumpViewport(panel);
            Assert.AreEqual(position, panel.Camera.GetPosition());

            SendMessage(panel.Handle, 0x0204, 2, point);
            SendMessage(panel.Handle, 0x0200, 2, point + 24);
            SendMessage(panel.Handle, 0x0205, 0, point + 24);
            Assert.AreNotEqual(position, panel.Camera.GetPosition());
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void HidingTheViewportStopsHeldKeysAndReleasesMouseCapture()
    {
        WithViewport((_, panel, _) =>
        {
            SampleCamera(panel);
            var initial = panel.Camera.GetPosition();
            SendMessage(panel.Handle, 0x0100, (nint)EditorKey.Left, 0);
            PumpViewport(panel);
            var moved = panel.Camera.GetPosition();
            Assert.AreNotEqual(initial, moved);

            panel.Visibility = Visibility.Collapsed;
            PumpViewport(panel);
            panel.Visibility = Visibility.Visible;
            PumpViewport(panel);
            Assert.AreEqual(moved, panel.Camera.GetPosition());

            nint point = (100 << 16) | 100;
            SendMessage(panel.Handle, 0x0204, 2, point);
            Assert.IsTrue(panel.Capture);
            panel.Visibility = Visibility.Collapsed;
            Assert.IsFalse(panel.Capture);
            SendMessage(panel.Handle, 0x0204, 2, point);
            Assert.IsFalse(panel.Capture);
            SendMessage(panel.Handle, 0x0100, (nint)EditorKey.Right, 0);
            SendMessage(panel.Handle, 0x020A, 120 << 16, point);
            panel.Visibility = Visibility.Visible;
            PumpViewport(panel);
            SendMessage(panel.Handle, 0x0200, 2, point + 24);
            SendMessage(panel.Handle, 0x0205, 0, point + 24);
            Assert.AreEqual(moved, panel.Camera.GetPosition());
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void FlyModeRestoresTheOrbitCameraWhenFocusOrVisibilityIsLost()
    {
        WithViewport((rig, panel, window) =>
        {
            var orbit = panel.Camera;
            panel.ToggleFlyMode(true);
            var flight = panel.Camera;
            panel.ToggleFlyMode(true);
            Assert.AreSame(flight, panel.Camera);
            Assert.IsTrue(rig.Workspace.Get<IViewportService>().FlyMode);

            SendMessage(panel.Handle, 0x0008, 0, 0);
            Assert.IsFalse(rig.Workspace.Get<IViewportService>().FlyMode);
            Assert.IsFalse(panel.Capture);
            Assert.AreSame(orbit, panel.Camera);

            panel.ToggleFlyMode(false);
            panel.ToggleFlyMode(true);
            window.Hide();
            Assert.IsFalse(rig.Workspace.Get<IViewportService>().FlyMode);
            Assert.AreSame(orbit, panel.Camera);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void FlyModeYieldsCaptureWithoutWaitingForFocusLoss()
    {
        WithViewport((rig, panel, window) =>
        {
            var orbit = panel.Camera;
            panel.ToggleFlyMode(true);
            panel.Capture = true;
            Assert.IsTrue(panel.Capture);
            nint owner = new WindowInteropHelper(window).Handle;

            try
            {
                SetCapture(owner);
                Assert.IsFalse(rig.Workspace.Get<IViewportService>().FlyMode);
                Assert.AreSame(orbit, panel.Camera);
                PumpViewport(panel);
                Assert.AreEqual(owner, GetCapture());
            }
            finally
            {
                if (GetCapture() == owner)
                    ReleaseCapture();
            }

            panel.ToggleFlyMode(true);
            SendMessage(panel.Handle, 0x001F, 0, 0);
            Assert.IsFalse(rig.Workspace.Get<IViewportService>().FlyMode);
            Assert.AreSame(orbit, panel.Camera);
            Assert.IsFalse(panel.Capture);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void FlightIgnoresOrbitZoomAndDoubleClickReset()
    {
        WithViewport((rig, panel, _) =>
        {
            nint point = (100 << 16) | 100;
            SendMessage(panel.Handle, 0x0204, 2, point);
            Assert.IsTrue(panel.Capture);
            panel.ToggleFlyMode(true);
            var flight = panel.Camera;
            Assert.IsFalse(panel.Capture);
            SendMessage(panel.Handle, 0x0205, 0, point);

            SendMessage(panel.Handle, 0x020A, 120 << 16, point);
            Assert.IsTrue(float.IsFinite(flight.Distance));

            SendMessage(panel.Handle, 0x0206, 2, point);
            Assert.IsFalse(panel.Capture);
            SendMessage(panel.Handle, 0x0205, 0, point);
            Assert.IsTrue(rig.Workspace.Get<IViewportService>().FlyMode);
            Assert.AreSame(flight, panel.Camera);
            SendMessage(panel.Handle, 0x0008, 0, 0);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void FlyModeRestoresTheLastViewWithoutResumingAnInterruptedCameraReset()
    {
        WithViewport((rig, panel, _) =>
        {
            rig.Workspace.Settings.SetAsync(ViewportSettings.AnimateCameraOnReset, true).Wait();
            panel.Camera.RotationX = 0.1f;
            panel.ResetCamera();
            panel.ToggleFlyMode(true);
            panel.Camera.Rotate(0.25f, -0.2f);
            var position = panel.Camera.GetPosition();
            var direction = panel.Camera.GetDirection();
            SendMessage(panel.Handle, 0x0008, 0, 0);
            PumpViewport(panel);

            Assert.IsTrue(Vector3.Distance(position, panel.Camera.GetPosition()) < 0.01f);
            Assert.IsTrue(Vector3.Distance(direction, Vector3.Normalize(panel.Camera.Target - position)) < 0.0001f);

            panel.ToggleFlyMode(true);
            panel.ResetCamera(forceNewCamera: true);
            Assert.IsFalse(rig.Workspace.Get<IViewportService>().FlyMode);
            Assert.IsInstanceOfType(panel.Camera, typeof(ArcBallCamera));
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void PreviewDepthOfFieldFollowsTheFrameIndependentlyOfSelection()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            var selected = new FlybyCameraInstance { DofMode = DofMode.None, DofStrength = 1.0f };
            workspace.Room.AddObject(workspace.Level, selected);
            workspace.Selection.SelectObject(selected);
            Assert.IsNull(panel.BuildDofOverlay());

            panel.ToggleCameraPreview(true);
            var position = rig.Handles.Camera.WorldPosition;
            var frame = FlybyFrameState.FromDegrees(position, 0.0f, 0.0f, 0.0f, 80.0f, 1024.0f, 256.0f, 1.0f, DofMode.Front);
            workspace.Get<ICameraRequests>().ShowPreviewFrame(frame);
            PumpViewport(panel);
            var overlay = panel.BuildDofOverlay();
            Assert.AreEqual(new Vector4(position, 256.0f), overlay?.CenterRange);
            Assert.AreEqual((float)DofMode.Front, overlay?.ColorStrength.W);

            selected.DofMode = DofMode.Back;
            frame.DofMode = DofMode.None;
            workspace.Get<ICameraRequests>().ShowPreviewFrame(frame);
            Assert.IsNull(panel.BuildDofOverlay());
            panel.ToggleCameraPreview(false);
            Assert.AreEqual((float)DofMode.Back, panel.BuildDofOverlay()?.ColorStrength.W);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void TheCommandOfTheFlyModeEndsACameraPreview_AndFliesFromTheViewBeforeIt()
    {
        WithViewport((rig, panel, _) =>
        {
            Workspace workspace = rig.Workspace;
            var flyby = new FlybyCameraInstance();
            workspace.Room.AddObject(workspace.Level, flyby);

            Vector3 position = panel.Camera.GetPosition();
            workspace.Get<ICameraRequests>().ToggleCameraPreview(true);
            workspace.Get<ICameraRequests>().ShowPreviewFrame(flyby);
            PumpViewport(panel);
            Assert.AreEqual(CameraPreviewType.Static, workspace.Get<IViewportService>().CameraPreview);
            Assert.IsTrue(Vector3.Distance(position, panel.Camera.GetPosition()) > 1.0f, "The preview shows what the flyby camera sees.");

            workspace.Get<ViewInteractiveCommands>().ToggleFlyMode();

            Assert.AreEqual(CameraPreviewType.None, workspace.Get<IViewportService>().CameraPreview);
            Assert.IsTrue(workspace.Get<IViewportService>().FlyMode);
            Assert.IsTrue(Vector3.Distance(position, panel.Camera.GetPosition()) < 0.01f);

            workspace.Get<ViewInteractiveCommands>().ToggleFlyMode();

            Assert.IsFalse(workspace.Get<IViewportService>().FlyMode);
            Assert.AreEqual(CameraPreviewType.None, workspace.Get<IViewportService>().CameraPreview);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ClosingCameraPreviewConsumesTheDragUntilTheNextPress()
    {
        WithViewport((rig, panel, _) =>
        {
            var orbit = panel.Camera;
            float rotation = orbit.RotationY;
            nint start = (100 << 16) | 100;
            nint end = start + 24;
            SendMessage(panel.Handle, 0x0204, 2, start);
            Assert.IsTrue(panel.Capture);
            panel.ToggleCameraPreview(true);
            Assert.IsFalse(panel.Capture);
            SendMessage(panel.Handle, 0x0205, 0, end);
            var preview = panel.Camera;
            Assert.AreNotSame(orbit, preview);
            panel.ToggleFlyMode(true);
            Assert.AreSame(preview, panel.Camera);
            Assert.IsFalse(rig.Workspace.Get<IViewportService>().FlyMode);

            void Drag()
            {
                SendMessage(panel.Handle, 0x0204, 2, start);
                SendMessage(panel.Handle, 0x0200, 2, end);
                SendMessage(panel.Handle, 0x0205, 0, end);
            }

            Drag();
            Assert.AreSame(orbit, panel.Camera);
            Assert.AreEqual(rotation, orbit.RotationY);
            Assert.IsFalse(panel.Capture);

            Drag();
            Assert.AreNotEqual(rotation, orbit.RotationY);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void SplitHighlightEndsOnTheBoundKeyOrFocusLoss()
    {
        WithViewport((rig, panel, _) =>
        {
            using var keys = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            rig.Provider.GetRequiredService<SplitHighlightKeys>().Attach(keys.Keys);
            rig.Workspace.Modes.HighlightSplit(1);
            SendMessage(panel.Handle, 0x0101, (nint)EditorKey.ShiftKey, 0);
            Assert.AreEqual(1, rig.Workspace.Modes.HighlightedSplit);

            SendMessage(panel.Handle, 0x0101, (nint)EditorKey.D1, 0);
            Assert.AreEqual(0, rig.Workspace.Modes.HighlightedSplit);

            rig.Workspace.Modes.HighlightSplit(1);
            SendMessage(panel.Handle, 0x0008, 0, 0);
            Assert.AreEqual(0, rig.Workspace.Modes.HighlightedSplit);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(false, DisplayName = "The texture is stretched over the wall")]
    [DataRow(true, DisplayName = "The pieces are rows")]
    public void AGridPaintDrag_CountsTheRowsFromTheClickedPieceInEveryBlock_AndIsOneUndoStep(bool countsWallPieces)
    {
        WithViewport((rig, panel, _) =>
        {
            // The first block of the wall has three pieces, the middle, the floor part and its split, and the next one has no split.
            const int click = Level.FullClickHeight;
            var builder = new LevelBuilder(TRVersion.Game.TombEngine);
            RoomBuilder hall = builder.AddRoom("Hall", 12, 12, ceiling: 16 * click);

            for (int x = 4; x < 8; x++)
            {
                hall.FloorCorners(x, 0, 8 * click, 8 * click, 8 * click, 8 * click);

                if (x < 6)
                    hall.FloorSplit(x, 0, new SectorSplit { XnZp = 5 * click, XpZp = 5 * click, XpZn = 5 * click, XnZn = 5 * click });
            }

            Workspace workspace = rig.Workspace;
            Room room = hall.Room;

            workspace.Open(builder.Build());
            workspace.Selection.SelectRooms([room]);
            workspace.Modes.SwitchMode(EditorMode.FaceEdit);
            workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.GridPaint, GridSize = PaintGridSize.Grid2x2 });
            workspace.Picks.SelectTexture(new TextureArea
            {
                Texture = new LevelTexture(),
                TexCoord0 = new Vector2(0.0f, 64.0f),
                TexCoord1 = new Vector2(0.0f, 0.0f),
                TexCoord2 = new Vector2(64.0f, 0.0f),
                TexCoord3 = new Vector2(64.0f, 64.0f)
            });
            workspace.Settings.SetAsync(UiStateSettings.GridPaintCountsWallPieces, countsWallPieces).Wait();

            Vector3 target = room.WorldPos + new Vector3(6.0f * Level.SectorSizeUnit, 7.0f * click, Level.SectorSizeUnit);

            panel.Camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 6000, 10, 100000, 1);

            if (panel.Camera.GetPosition().Z < target.Z)
                panel.Camera = new ArcBallCamera(target, 0, MathF.PI, -1.57f, 1.57f, 6000, 10, 100000, 1);

            SampleCamera(panel);

            nint first = PointOf(4.5f, 6.5f);
            nint next = PointOf(6.5f, 6.5f);

            SendMessage(panel.Handle, 0x0200, 0, first);
            SendMessage(panel.Handle, 0x0201, 1, first);
            SendMessage(panel.Handle, 0x0200, 1, next);
            SendMessage(panel.Handle, 0x0202, 0, next);

            for (int x = 4; x < 8; x++)
            {
                Assert.AreEqual(countsWallPieces ? (32.0f, 64.0f) : (0.0f, 32.0f), HeightsOf(x, SectorFace.Wall_PositiveZ_Middle), $"{x}, middle");
                Assert.AreEqual(countsWallPieces ? (0.0f, 32.0f) : (32.0f, x < 6 ? 44.0f : 64.0f), HeightsOf(x, SectorFace.Wall_PositiveZ_QA), $"{x}, floor part");

                if (x < 6)
                    Assert.AreEqual(countsWallPieces ? (32.0f, 64.0f) : (44.0f, 64.0f), HeightsOf(x, SectorFace.Wall_PositiveZ_Floor2), $"{x}, split");
            }

            workspace.Undo.Undo();

            for (int x = 4; x < 8; x++)
                Assert.IsNull(room.Sectors[x, 0].GetFaceTexture(SectorFace.Wall_PositiveZ_QA).Texture, "One undo takes the whole drag back.");

            // The point of the viewport that shows a point of the wall, by its sectors and clicks.
            nint PointOf(float x, float clicks)
            {
                var size = panel.ClientSize;
                Vector3 point = room.WorldPos + new Vector3(x * Level.SectorSizeUnit, clicks * click, Level.SectorSizeUnit);
                Vector4 clip = Vector4.Transform(new Vector4(point, 1.0f), panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));

                return ((int)((0.5f - clip.Y / clip.W * 0.5f) * size.Height) << 16) | (int)((0.5f + clip.X / clip.W * 0.5f) * size.Width);
            }

            // The highest and the lowest point of the texture on a face.
            (float Top, float Bottom) HeightsOf(int x, SectorFace face)
            {
                TextureArea texture = room.Sectors[x, 0].GetFaceTexture(face);

                return (texture.GetRect().Start.Y, texture.GetRect().End.Y);
            }
        });
    }

    private static void ClickCenter(LevelPanel panel)
    {
        var size = panel.ClientSize;
        nint position = ((size.Height / 2) << 16) | (size.Width / 2);
        SendMessage(panel.Handle, 0x0201, 1, position);
        SendMessage(panel.Handle, 0x0202, 0, position);
    }

    [DllImport("user32.dll")]
    private static extern nint SetCapture(nint window);

    [DllImport("user32.dll")]
    private static extern nint GetCapture();

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint buttons, nint position);

    [TestMethod]
    [TestCategory("Vulkan")]
    public void BrushWheelDiscardsPartialStepsAcrossInputInterruptions()
    {
        WithViewport((rig, panel, _) =>
        {
            rig.Workspace.Modes.SwitchMode(EditorMode.ObjectPlacement);
            var settings = rig.Workspace.Settings;
            settings.SetAsync(UiStateSettings.ObjectBrushRadius, 1024.0f).Wait();

            void Scroll(int delta) => Assert.IsTrue(panel.HandleBrushWheelScroll(delta, default, EditorKey.Shift));

            Scroll(90);
            SendMessage(panel.Handle, 0x0101, (nint)EditorKey.ShiftKey, 0);
            Scroll(90);
            Assert.AreEqual(1024.0f, settings.Get(UiStateSettings.ObjectBrushRadius));

            panel.IsEnabled = false;
            panel.IsEnabled = true;
            Scroll(90);
            Assert.AreEqual(1024.0f, settings.Get(UiStateSettings.ObjectBrushRadius));

            rig.Workspace.Modes.SwitchMode(EditorMode.FaceEdit);
            rig.Workspace.Modes.SwitchMode(EditorMode.ObjectPlacement);
            Scroll(90);
            Assert.AreEqual(1024.0f, settings.Get(UiStateSettings.ObjectBrushRadius));
            Scroll(30);
            Assert.AreEqual(1088.0f, settings.Get(UiStateSettings.ObjectBrushRadius));
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void BrushWheelAccumulatesOnlyWithinTheSameAdjustment()
    {
        WithViewport((rig, panel, _) =>
        {
            rig.Workspace.Modes.SwitchMode(EditorMode.ObjectPlacement);
            var settings = rig.Workspace.Settings;
            settings.SetAsync(UiStateSettings.ObjectBrushRadius, 1024.0f).Wait();
            settings.SetAsync(UiStateSettings.ObjectBrushDensity, 1.0f).Wait();
            settings.SetAsync(UiStateSettings.ObjectBrushRotation, 5.0f).Wait();

            Assert.IsTrue(panel.HandleBrushWheelScroll(90, default, EditorKey.Shift));
            Assert.AreEqual(1024.0f, settings.Get(UiStateSettings.ObjectBrushRadius));
            Assert.IsTrue(panel.HandleBrushWheelScroll(60, default, EditorKey.Shift));
            Assert.AreEqual(1088.0f, settings.Get(UiStateSettings.ObjectBrushRadius));

            const EditorKey density = EditorKey.Shift | EditorKey.Control;
            Assert.IsTrue(panel.HandleBrushWheelScroll(90, default, density));
            Assert.AreEqual(1.0f, settings.Get(UiStateSettings.ObjectBrushDensity));
            Assert.IsTrue(panel.HandleBrushWheelScroll(150, default, density));
            Assert.AreEqual(1.2f, settings.Get(UiStateSettings.ObjectBrushDensity));

            Assert.IsTrue(panel.HandleBrushWheelScroll(-240, default, EditorKey.Alt));
            Assert.AreEqual(355.0f, settings.Get(UiStateSettings.ObjectBrushRotation));
            Assert.IsFalse(panel.HandleBrushWheelScroll(120, default, EditorKey.None));
        });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void FailedGeometryNotificationResumesRendering(bool undo)
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            Workspace workspace = rig.Workspace;
            var room = workspace.Room;
            var failure = new InvalidOperationException();
            bool suspended = false;
            bool resumed = false;

            void OnMessage(object change)
            {
                if (change is RenderingSuspendedMessage)
                    suspended = true;
                else if (change is RoomGeometryChangedMessage)
                    throw failure;
                else if (change is RenderingResumedMessage)
                    resumed = suspended;
            }

            using IDisposable listener = workspace.Hear(OnMessage);

            var error = Assert.ThrowsException<InvalidOperationException>(() =>
            {
                if (undo)
                    new GeometryUndoInstance(workspace.Undo, room).UndoAction();
                else
                    workspace.Get<RoomRebuild>().RebuildArea(room, room.LocalArea);
            });

            Assert.AreSame(failure, error);
            Assert.IsTrue(resumed);
        });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SafeModeIsStoredOnlyWhenDrawingRanOutOfMemory(bool outOfMemory)
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using LevelPanel panel = ViewportRig.CreatePanel(rig);
            Exception failure = outOfMemory ? new InsufficientMemoryException() : new InvalidOperationException("The device was lost.");

            _ = typeof(RenderingPanel).GetMethod("ReportRenderingError", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(panel, [failure]);

            Assert.AreEqual(outOfMemory, rig.Workspace.Settings.Get(ViewportSettings.SafeMode));
        });
    }

    private static void WithViewport(Action<SurfaceRig, LevelPanel, Window> verify)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using LevelPanel panel = ViewportRig.CreatePanel(rig);
            panel.InitializeRendering();

            var window = new Window
            {
                Content = panel,
                Width = 320,
                Height = 320,
                Left = -10000,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None
            };

            try
            {
                window.Show();
                // Native viewport input reads the thread keyboard state even for synthetic messages.
                using var modifiers = new PostedKeys();
                modifiers.Hold();
                verify(rig, panel, window);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static void PumpViewport(LevelPanel panel)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) => frame.Continue = false;
        timer.Start();
        panel.Invalidate();
        Dispatcher.PushFrame(frame);
        timer.Stop();

        Assert.IsNull(panel.RenderingError, panel.RenderingError?.ToString());
    }

    private static float SampleCamera(LevelPanel panel)
    {
        PumpViewport(panel);
        var size = panel.ClientSize;
        var forward = Vector3.Normalize(panel.Camera.GetTarget() - panel.Camera.GetPosition());
        var center = panel.GetRay(size.Width * 0.5f, size.Height * 0.5f);
        Assert.IsTrue(Vector3.Dot(forward, center.Direction) > 0.999f);

        var edge = panel.GetRay(size.Width, size.Height * 0.5f);
        return Vector3.Dot(forward, edge.Direction);
    }
}
