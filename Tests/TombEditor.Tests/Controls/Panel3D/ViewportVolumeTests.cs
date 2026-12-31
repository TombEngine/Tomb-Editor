using System.Numerics;
using System.Reflection;
using TestSupport;
using TombEditor.Rendering;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Text;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>Volumes under the pointer in the 3D view: a click on their outline selects them, the outline lights up before it, and the gizmo comes first.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportVolumeTests
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

    [TestMethod]
    public void AClickOnTheOutlineSelects_AndOneIntoTheAreaDoesNot()
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);
            BoxVolumeInstance turned = stage.AddBox(8, 4, yaw: 30.0f);
            var sphere = stage.Add(new SphereVolumeInstance { Scale = 16.0f }, 4, 8);

            stage.Click(stage.OnEdge(box));
            Assert.AreSame(box, stage.Selected);

            stage.Click(stage.OnEdge(turned));
            Assert.AreSame(turned, stage.Selected);

            stage.Click(stage.OnRim(sphere));
            Assert.AreSame(sphere, stage.Selected);

            stage.Workspace.Selection.SelectObject(null);
            stage.Click(At(stage.Panel, turned.WorldPosition + new Vector3(-400.0f, 1024.0f, 500.0f)));
            Assert.IsNull(stage.Selected, "The area of the volume is no part of its outline.");
        });

    [TestMethod]
    public void TheToleranceIsTheSameFromEveryDistance()
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);

            foreach (float distance in new[] { 4000.0f, 16000.0f, 40000.0f })
            {
                stage.LookAt(box, distance);

                nint edge = stage.OnEdge(box);

                Assert.AreSame(box, stage.Point(edge + 4), $"{distance}: beside the edge");
                Assert.AreSame(box, stage.Point(edge - 4), $"{distance}: beside the edge");

                // The other edges are on the inner side.
                int outward = (edge & 0xFFFF) > stage.Panel.ClientSize.Width / 2 ? 1 : -1;
                Assert.IsNull(stage.Point(edge + (outward * 8)), $"{distance}: too far outside");
            }
        });

    [TestMethod]
    [DataRow(false, false, false)]
    [DataRow(true, false, true)]
    [DataRow(false, true, false)]
    public void OnlyTheSelectionTool_AndNoKeyOfTheSectors_TakesAnOutline(bool usesOtherTool, bool shift, bool hasAction)
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);
            nint edge = stage.OnEdge(box);

            if (usesOtherTool)
                stage.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Brush });

            if (hasAction)
                stage.Workspace.Modes.SetAction(new EditorActionRelocateCamera());

            stage.Keys.Hold(shift: shift);

            Assert.AreEqual(!usesOtherTool && !shift && !hasAction, stage.Point(edge) == box);
            stage.Keys.Hold();
        });

    [TestMethod]
    public void WhatIsHiddenIsNotTaken()
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance below = stage.AddBox(4, 4, height: -4000.0f);
            BoxVolumeInstance onTheFloor = stage.AddBox(8, 4, height: 1024.0f);

            Assert.IsNull(stage.Point(stage.OnEdge(below)), "The floor is in front.");
            Assert.AreSame(onTheFloor, stage.Point(stage.OnEdge(onTheFloor, bottom: true)), "An edge that lies on the floor is seen.");

            stage.Panel.ShowVolumes = false;
            Assert.IsNull(stage.Point(stage.OnEdge(onTheFloor)));
        });

    [TestMethod]
    public void AGameWithoutVolumes_HasOnlyTheirIcons()
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);
            nint edge = stage.OnEdge(box);
            nint icon = At(stage.Panel, box.WorldPosition);

            stage.Workspace.Level.Settings.GameVersion = TRVersion.Game.TR4;
            stage.Click(edge);
            Assert.IsNull(stage.Selected);
            stage.Click(icon);
            Assert.AreSame(box, stage.Selected);
        });

    [TestMethod]
    public void OfEdgesOverEachOther_TheNearestIsTaken_AndTwoAtOnePlaceDoNotFlicker()
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance low = stage.AddBox(4, 4, height: 1100.0f);
            BoxVolumeInstance first = stage.AddBox(8, 4);
            _ = stage.AddBox(8, 4);

            nint edge = stage.OnEdge(low);
            var high = new BoxVolumeInstance { Size = new Vector3(1024.0f) };

            // An edge of the higher box covers the one of the lower box.
            Vector3 eye = stage.Panel.Camera.GetPosition();
            Vector3 place = Vector3.Lerp(MiddleOfEdge(low), eye, 0.2f);
            high.Position = place - stage.Room.WorldPos - new Vector3(512.0f, 512.0f, 0.0f);
            _ = stage.Room.AddObject(stage.Workspace.Level, high);

            Assert.AreSame(high, stage.Point(edge));

            for (int i = 0; i < 4; i++)
                Assert.AreSame(first, stage.Point(stage.OnEdge(first) + (i % 2)));

            stage.Click(edge);
            Assert.AreSame(high, stage.Selected);
        });

    [TestMethod]
    public void AnIconComesBeforeTheOutlineBelowIt()
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);
            var small = stage.Add(new BoxVolumeInstance { Size = new Vector3(900.0f) }, 4, 4);

            // The icon of the small box stands over an edge of the other one.
            small.Position = MiddleOfEdge(box) - stage.Room.WorldPos - (Vector3.UnitY * 1000.0f);
            Assert.AreSame(small, stage.Point(At(stage.Panel, small.WorldPosition)));
        });

    [TestMethod]
    public void AModelInFrontHidesTheOutline()
        => WithVolumes((stage) =>
        {
            // A model that lies flat, with both sides, so that it does not matter from where the camera looks.
            WadPolygon Face(int second, int fourth) => new() { Shape = WadPolygonShape.Quad, Index0 = 0, Index1 = second, Index2 = 2, Index3 = fourth, Texture = new TextureArea { Texture = new WadTexture(ImageC.CreateNew(1, 1)) } };
            var model = new WadStatic(new WadStaticId(900))
            {
                Mesh = new WadMesh { VertexPositions = [new(-400, 0, -400), new(400, 0, -400), new(400, 0, 400), new(-400, 0, 400)], Polys = [Face(1, 3), Face(3, 1)] }
            };

            var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
            wad.Statics.Add(model.Id, model);
            stage.Workspace.Level.Settings.Wads.Add(InMemoryWad.Create(wad));

            var statue = new StaticInstance { WadObjectId = model.Id, Position = new Vector3(4.0f * Level.SectorSizeUnit, 3000.0f, 4.0f * Level.SectorSizeUnit) };
            _ = stage.Room.AddObject(stage.Workspace.Level, statue);
            stage.Panel.ShowStatics = true;

            Vector3 eye = stage.Panel.Camera.GetPosition();
            Vector3 way = Vector3.Normalize(statue.WorldPosition - eye);
            BoxVolumeInstance box = stage.AddBox(4, 4);

            // The middle of an edge stands right behind the model.
            box.Position += statue.WorldPosition + (way * 1200.0f) - MiddleOfEdge(box);
            nint place = At(stage.Panel, MiddleOfEdge(box));

            stage.Click(place);
            Assert.AreSame(statue, stage.Selected);
            stage.Workspace.Selection.SelectObject(null);
            Assert.IsNull(stage.Point(place));

            stage.Panel.ShowStatics = false;
            Assert.AreSame(box, stage.Point(place));
        });

    [TestMethod]
    public void AMoveAndItsFramesAskTheLevelOnce_HoweverManyOutlinesAreThere()
        => WithVolumes((stage) =>
        {
            stage.LookAt(stage.AddBox(4, 4), 16000.0f);
            BoxVolumeInstance[] hidden = [.. Enumerable.Range(0, 30).Select(i => stage.AddBox(8, 4, height: -3000.0f - (i * 100.0f)))];

            // The boxes stand behind each other, as the camera sees them.
            nint covered = stage.OnEdge(hidden[0]);
            stage.PutBehind(hidden, covered);

            Assert.IsNull(stage.Point(covered));
            Assert.IsTrue(stage.CountLevelPicks(covered + 1) <= 2, "What hides one place is asked first for the others.");

            BoxVolumeInstance[] seen = [.. Enumerable.Range(0, 30).Select(i => stage.AddBox(8, 8, height: 3000.0f - (i * 20.0f)))];
            nint edge = stage.OnEdge(seen[0]);
            stage.PutBehind(seen, edge);

            Assert.AreSame(seen[0], stage.Point(edge));
            Assert.AreEqual(2, stage.CountLevelPicks(edge + 1), "One for the objects and one for the nearest place.");
            Assert.AreEqual(0, stage.CountLevelPicks(At(stage.Panel, stage.Room, 2, 8)), "No volume is there.");
        });

    /// <summary>A frame that is only drawn because the time of the animations went on has the same volume under the pointer as the one before.</summary>
    [TestMethod]
    public void AFrameOfTheAnimations_DoesNotLookForTheVolumeAgain()
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);
            stage.LookAt(box, 16000.0f);
            Assert.AreSame(box, stage.Point(stage.OnEdge(box)));

            var goOn = typeof(LevelPanel).GetMethod("RedrawAnimations", Fields)!.CreateDelegate<Action>(stage.Panel);
            int before = stage.Panel.LevelPickCount;

            goOn();
            Assert.AreSame(box, stage.Pointed);
            Assert.AreEqual(before, stage.Panel.LevelPickCount);

            // Anything else can have changed what is there, also while the animations go on.
            _ = stage.Room.RemoveObject(stage.Workspace.Level, box);
            stage.Panel.Invalidate();
            goOn();
            Assert.IsNull(stage.Pointed);
        });

    /// <summary>A held key or an action takes the light away and gives it back while the pointer rests and only the animations draw.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AFrameOfTheAnimations_FollowsWhatAClickWouldTake(bool isAction)
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);
            Assert.AreSame(box, stage.Point(stage.OnEdge(box)));

            var goOn = typeof(LevelPanel).GetMethod("RedrawAnimations", Fields)!.CreateDelegate<Action>(stage.Panel);

            if (isAction)
                stage.Workspace.Modes.SetAction(new EditorActionRelocateCamera());
            else
                stage.Keys.Hold(shift: true);

            goOn();
            Assert.IsNull(stage.Pointed);

            if (isAction)
                stage.Workspace.Modes.SetAction(null);
            else
                stage.Keys.Hold();

            goOn();
            Assert.AreSame(box, stage.Pointed);
        });

    /// <summary>The wheel changes the camera, and the pointer moves by a pixel before the frame with that camera is drawn.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMoveBeforeTheFrameOfAZoom_DoesNotKeepTheOldLight(bool moves)
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);
            stage.LookAt(box, 16000.0f);
            nint edge = stage.OnEdge(box);

            Assert.AreSame(box, stage.Point(edge));

            // Far enough that the edge leaves the pointer.
            typeof(LevelPanel).GetMethod("OnMouseWheelScroll", Fields)!.Invoke(stage.Panel, [-1200, new System.Drawing.Point((int)(edge & 0xFFFF), (int)(edge >> 16))]);

            if (moves)
                stage.Move(edge + 1);

            stage.Frame();
            Assert.IsNull(stage.Pointed);
        });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnOutlineInAnotherRoom_FollowsTheSettingForEveryClick(bool isAllowed)
    {
        var opened = new List<ObjectInstance>();

        WithVolumes((stage) =>
        {
            Level level = stage.Workspace.Level;
            stage.Workspace.Settings.SetAsync(ViewportSettings.SelectObjectsInAnyRoom, isAllowed).Wait();
            stage.Workspace.Settings.SetAsync(ViewportSettings.AnimateCameraOnDoubleClickRoomSwitch, false).Wait();

            var room = new Room(level, 12, 12, Vector3.One, "Other") { Position = new VectorInt3(200, 0, 200) };
            level.Rooms[Array.FindIndex(level.Rooms, static other => other is null)] = room;
            room.Rebuild(relight: false);

            var box = new BoxVolumeInstance { Size = new Vector3(2048.0f), Position = new Vector3(6000.0f, 1500.0f, 6000.0f) };
            _ = room.AddObject(level, box);
            stage.Panel.ShowAllRooms = true;
            stage.LookAt(box, 12000.0f);

            nint edge = stage.OnEdge(box);

            Assert.AreEqual(isAllowed, stage.Point(edge) == box, "The outline lights up.");
            Assert.AreEqual(isAllowed, stage.PickForMenu(edge) == box, "A right click takes it.");

            Send(stage.Panel, LeftDown, 1, edge);
            Send(stage.Panel, LeftUp, 0, edge);
            Send(stage.Panel, LeftDoubleClick, 1, edge);
            Send(stage.Panel, LeftUp, 0, edge);

            Assert.AreEqual(isAllowed ? 1 : 0, opened.Count);
            Assert.AreEqual(!isAllowed, stage.Workspace.Selection.Room == room, "Without the volume the double click goes to the room.");
        }, (instance, _) => opened.Add(instance));
    }

    [TestMethod]
    public void AMoveFarFromEveryVolumeAllocatesNothing()
        => WithVolumes((stage) =>
        {
            _ = stage.AddBox(4, 4);
            stage.Move(At(stage.Panel, stage.Room, 8, 8));

            var find = typeof(LevelPanel).GetMethod("FindPointedObject", Fields)!.CreateDelegate<Func<PositionBasedObjectInstance?>>(stage.Panel);

            for (int i = 0; i < 100; i++)
                _ = find();

            long before = GC.GetAllocatedBytesForCurrentThread();

            for (int i = 0; i < 100; i++)
                Assert.IsNull(find());

            Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        });

    [TestMethod]
    public void TheOutlineLightsUpWhereAClickTakesIt_AndTheViewIsDrawnOnlyForAChange()
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);
            nint edge = stage.OnEdge(box);
            nint beside = At(stage.Panel, stage.Room, 8, 8);

            stage.Move(beside);
            Assert.AreEqual(0, stage.CountFrames(beside + 1, beside + 2, beside + 3), "No volume is near.");
            Assert.AreEqual(1, stage.CountFrames(edge, edge + 1, edge - 1, edge), "The outline lights up once.");
            Assert.AreSame(box, stage.Pointed);
            Assert.AreEqual(1, stage.CountFrames(beside, beside + 1), "It goes out once.");
            Assert.IsNull(stage.Pointed);

            // A drag that begins beside the volume.
            Send(stage.Panel, LeftDown, 1, beside);
            Send(stage.Panel, MouseMove, 1, edge);
            Assert.IsNull(stage.Pointed);
            Send(stage.Panel, LeftUp, 0, edge);
            Send(stage.Panel, MouseMove, 0, edge);
            Assert.AreSame(box, stage.Pointed);

            Send(stage.Panel, RightDown, 2, edge);
            Assert.IsNull(stage.Pointed);
            Send(stage.Panel, RightUp, 0, edge + 10); // Away from the press, so no menu opens.

            Assert.AreSame(box, stage.Point(edge));
            stage.Workspace.Selection.SelectObject(box);
            Assert.IsNull(stage.Pointed, "A selected volume has the gizmo.");

            stage.Workspace.Selection.SelectObject(new ObjectGroup([box]));
            Assert.IsNull(stage.Pointed);

            stage.Workspace.Selection.SelectObject(null);
            Assert.AreSame(box, stage.Pointed);
            stage.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Brush });
            Assert.IsNull(stage.Pointed);
            stage.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection });
            Assert.AreSame(box, stage.Pointed);

            Send(stage.Panel, MouseLeave, 0, 0);
            Assert.IsNull(stage.Pointed);
        });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADoubleClickOnTheOutlineOrTheIcon_OpensTheProperties(bool onIcon)
    {
        var opened = new List<ObjectInstance>();

        WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);
            Vector3 position = box.Position;

            stage.CreateGizmo();
            stage.LookAt(box, 5000.0f);

            // Near the edge of the icon, which is small after the first click.
            nint place = onIcon ? stage.FindEdgeOfIcon(box) : stage.OnEdge(box);

            Send(stage.Panel, LeftDown, 1, place);
            Send(stage.Panel, LeftUp, 0, place);
            Assert.AreSame(box, stage.Selected);
            Send(stage.Panel, LeftDoubleClick, 1, place);
            Send(stage.Panel, LeftUp, 0, place);

            CollectionAssert.AreEqual(new ObjectInstance[] { box }, opened);
            Assert.AreSame(box, stage.Selected);
            Assert.AreEqual(position, box.Position);
            Assert.IsTrue(stage.Workspace.Selection.Sectors.Empty);
            Assert.IsFalse(stage.Panel.IsGestureRunning);
        }, (instance, _) => opened.Add(instance));
    }

    [TestMethod]
    public void AHandleOfTheGizmoComesBeforeAnOutline_AndCanBeDragged()
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);
            stage.CreateGizmo();
            stage.Workspace.Selection.SelectObject(box);
            stage.Frame();

            Vector3 tip = GetArrowTip(stage.Workspace, stage.Panel, box.WorldPosition);
            var other = stage.Add(new BoxVolumeInstance { Size = new Vector3(1024.0f) }, 4, 4);

            other.Position = tip - stage.Room.WorldPos + new Vector3(-512.0f, 0.0f, 0.0f);
            Assert.IsNull(stage.Point(At(stage.Panel, tip)), "The handle is above the edge.");

            Vector3 start = box.Position;
            Send(stage.Panel, LeftDown, 1, At(stage.Panel, tip));
            Send(stage.Panel, MouseMove, 1, At(stage.Panel, tip + (Vector3.UnitX * 1100.0f)));
            Send(stage.Panel, LeftUp, 0, At(stage.Panel, tip + (Vector3.UnitX * 1100.0f)));

            Assert.AreSame(box, stage.Selected);
            Assert.AreEqual(1024.0f, box.Position.X - start.X, 0.1f);
        });

    [TestMethod]
    public void TheSettingBringsTheFixedSizeBack()
        => WithVolumes((stage) =>
        {
            BoxVolumeInstance box = stage.AddBox(4, 4);
            stage.CreateGizmo();
            stage.Workspace.Selection.SelectObject(box);

            float near = SizeAt(4000.0f);
            float far = SizeAt(16000.0f);

            Assert.AreEqual(4.0f, far / near, 0.01f, "In the world the gizmo grows with the distance, so it stays the same on the screen.");
            Assert.IsNotNull(stage.Scene.GizmoState!.Value.View);

            stage.Workspace.Settings.SetAsync(GizmoSettings.HasFixedSize, true).Wait();
            Assert.AreEqual(1536.0f, SizeAt(4000.0f));
            Assert.AreEqual(1536.0f, SizeAt(16000.0f));
            Assert.IsNull(stage.Scene.GizmoState!.Value.View);

            stage.Workspace.Settings.SetAsync(GizmoSettings.HasFixedSize, false).Wait();
            Assert.AreEqual(near, SizeAt(4000.0f));

            float SizeAt(float distance)
            {
                stage.LookAt(box, distance);
                return stage.Scene.GizmoState!.Value.Size;
            }
        });

    // The middle of an edge along Z on the top of a box, on the side of the higher X.
    private static Vector3 MiddleOfEdge(BoxVolumeInstance box)
        => Vector3.Transform(new Vector3(box.Size.X, box.Size.Y, box.Size.Z * 0.2f) * 0.5f, box.RotationPositionMatrix);

    private static void WithVolumes(Action<Stage> test, Action<ObjectInstance, TombLib.Services.IWindowOwner?>? editObject = null)
        => WithView(null, (rig, panel, keys) =>
        {
            rig.Workspace.Level.Settings.GameVersion = TRVersion.Game.TombEngine;
            panel.ShowVolumes = true;
            panel.ShowAllRooms = false;
            panel.ShowPortals = false;
            test(new Stage(rig.Workspace, panel, keys));
        }, editObject);

    private const uint MouseLeave = 0x02A3;

    private sealed record Stage(Workspace Workspace, LevelPanel Panel, PostedKeys Keys)
    {
        public Room Room => Workspace.Room;

        public ObjectInstance? Selected => Workspace.Selection.Object;

        /// <summary>Gets what the next frame shows.</summary>
        public RenderScene Scene
            => (RenderScene)typeof(LevelPanel).GetMethod("CreateScene", Fields)!.Invoke(Panel, [Array.Empty<TextLabel>(), null, null])!;

        /// <summary>Gets the volume that is lit in the next frame.</summary>
        public VolumeInstance? Pointed => Scene.PointedObject as VolumeInstance;

        public BoxVolumeInstance AddBox(int x, int z, float yaw = 0.0f, float height = 1500.0f)
        {
            var box = Add(new BoxVolumeInstance { Size = new Vector3(2048.0f), RotationY = yaw }, x, z);
            box.Position = box.Position with { Y = height };
            return box;
        }

        public T Add<T>(T volume, int x, int z) where T : VolumeInstance
        {
            volume.Position = new Vector3(x * Level.SectorSizeUnit, 1500.0f, z * Level.SectorSizeUnit);
            _ = Room.AddObject(Workspace.Level, volume);
            return volume;
        }

        public nint OnEdge(BoxVolumeInstance box, bool bottom = false)
            => At(Panel, MiddleOfEdge(box) - (bottom ? Vector3.UnitY * box.Size.Y : Vector3.Zero));

        public nint OnRim(SphereVolumeInstance sphere)
        {
            Assert.IsTrue(VolumeOutline.TryGetRim(sphere, Panel.Camera.GetPosition(), out VolumeOutline.Rim rim));
            return At(Panel, rim.GetPoint(5));
        }

        public void Frame()
        {
            Panel.UpdateDisplayedCamera();
            _ = Panel.CollectVisibleRooms();
        }

        public void LookAt(BoxVolumeInstance box, float distance)
        {
            Panel.Camera = new ArcBallCamera(box.WorldPosition, 1.35f, 0.0f, -1.57f, 1.57f, distance, 10.0f, 1000000.0f, 1.0f);
            Frame();
        }

        // Without a graphics device a view has no gizmo.
        public void CreateGizmo()
            => typeof(LevelPanel).GetMethod("CreateGizmo", Fields)!.Invoke(Panel, null);

        public void Move(nint place)
            => Send(Panel, MouseMove, 0, place);

        public VolumeInstance? Point(nint place)
        {
            Move(place);
            return Pointed;
        }

        public void Click(nint place)
        {
            Move(place);
            Send(Panel, LeftDown, 1, place);
            Send(Panel, LeftUp, 0, place);
        }

        // The last pixel to the right that still takes the icon of the box.
        public nint FindEdgeOfIcon(BoxVolumeInstance box)
        {
            nint place = At(Panel, box.WorldPosition);

            while (Point(place + 1) == box)
                place++;

            Assert.IsTrue(place - At(Panel, box.WorldPosition) > 14, "The icon is larger than the small one.");
            return place;
        }

        // Moves volumes along the line of sight, so that all have an edge at the same pixel.
        public void PutBehind(BoxVolumeInstance[] boxes, nint place)
        {
            Vector3 eye = Panel.Camera.GetPosition();
            Vector3 first = MiddleOfEdge(boxes[0]);
            Vector3 way = Vector3.Normalize(first - eye);

            for (int i = 1; i < boxes.Length; i++)
            {
                boxes[i].Position += first + (way * i * 40.0f) - MiddleOfEdge(boxes[i]);
                Assert.IsTrue(Math.Abs(OnEdge(boxes[i]) - place) <= 1);
            }
        }

        // The picks of a move and of two frames that follow.
        public int CountLevelPicks(nint place)
        {
            int before = Panel.LevelPickCount;

            Move(place);
            _ = Scene;
            _ = Scene;

            return Panel.LevelPickCount - before;
        }

        // What a right click takes for its menu.
        public ObjectInstance? PickForMenu(nint place)
        {
            var location = new System.Drawing.Point((int)(place & 0xFFFF), (int)(place >> 16));
            object? picked = typeof(LevelPanel).GetMethod("PickForClick", Fields)!.Invoke(Panel, [location, true, false]);

            return picked?.GetType().GetProperty("ObjectInstance")?.GetValue(picked) as ObjectInstance;
        }

        public int CountFrames(params nint[] places)
        {
            FieldInfo pending = typeof(RenderingPanel).GetField("_renderPending", Fields)!;
            int count = 0;

            foreach (nint place in places)
            {
                pending.SetValue(Panel, false);
                Move(place);

                if ((bool)pending.GetValue(Panel)!)
                    count++;
            }

            return count;
        }
    }
}
