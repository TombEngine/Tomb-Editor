using System.Numerics;
using System.Reflection;
using TestSupport;
using TombEditor.Rendering;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>An emitter whose model is left out for its flames: a click takes the box that marks it, and the box shows under the pointer before the click.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportEmitterTests
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

    [TestMethod]
    public void AClickBesideTheTrianglesTakesTheEmitter_OnlyWhileItsModelIsLeftOut()
        => WithEmitter(static stage =>
        {
            stage.Click(stage.InBox);
            Assert.AreSame(stage.Emitter, stage.Workspace.Selection.Object);

            stage.Workspace.Selection.SelectObject(null);
            stage.Panel.ShowParticleEffects = false;
            stage.Frame();
            stage.Click(stage.InBox);
            Assert.IsNull(stage.Workspace.Selection.Object, "Here the model has no triangle.");
            stage.Click(stage.OnModel);
            Assert.AreSame(stage.Emitter, stage.Workspace.Selection.Object);
        });

    [TestMethod]
    public void TheBoxShowsUnderThePointer_AndTheViewIsDrawnOnlyForAChange()
        => WithEmitter(static stage =>
        {
            stage.Move(stage.Beside);
            Assert.AreEqual(0, stage.CountFrames(stage.Beside + 1, stage.Beside + 2));
            Assert.AreEqual(1, stage.CountFrames(stage.InBox, stage.InBox + 1, stage.OnModel), "It comes once.");
            Assert.AreSame(stage.Emitter, stage.Pointed);
            Assert.AreEqual(1, stage.CountFrames(stage.Beside, stage.Beside + 1), "It goes once.");
            Assert.IsNull(stage.Pointed);

            stage.Move(stage.InBox);
            stage.Workspace.Selection.SelectObject(stage.Emitter);
            Assert.IsNull(stage.Pointed, "A selected emitter has its own box.");
        });

    [TestMethod]
    public void WhatStandsBeforeTheBoxIsTaken()
        => WithEmitter(static stage =>
        {
            stage.Move(stage.InBox);
            Assert.AreSame(stage.Emitter, stage.Pointed);

            // The floor is in front.
            stage.Emitter.Position -= Vector3.UnitY * 1500.0f;
            nint place = stage.At(new Vector3(-80.0f));
            stage.Move(place);
            Assert.IsNull(stage.Pointed);
            stage.Click(place);
            Assert.IsNull(stage.Workspace.Selection.Object);
        });

    [TestMethod]
    public void OfTwoEmittersAtOnePlace_ThePointerShowsTheOneThatAClickTakes()
        => WithEmitter(static stage =>
        {
            var other = new MoveableInstance { WadObjectId = stage.Emitter.WadObjectId, Position = stage.Emitter.Position };
            _ = stage.Room.AddObject(stage.Workspace.Level, other);
            stage.Frame();

            for (int i = 0; i < 4; i++)
            {
                stage.Move(stage.InBox + (i % 2));
                Assert.AreSame(stage.Emitter, stage.Pointed);
            }

            stage.Click(stage.InBox);
            Assert.AreSame(stage.Emitter, stage.Workspace.Selection.Object);
        });

    [TestMethod]
    public void WhileOnlyTheAnimationsDraw_TheBoxFollowsAHeldKey()
        => WithEmitter(static stage =>
        {
            stage.Move(stage.InBox);
            Assert.AreSame(stage.Emitter, stage.Pointed);

            stage.Keys.Hold(alt: true);
            stage.GoOn();
            Assert.IsNull(stage.Pointed);

            stage.Keys.Hold();
            stage.GoOn();
            Assert.AreSame(stage.Emitter, stage.Pointed);

            int before = stage.Panel.LevelPickCount;
            stage.GoOn();
            Assert.AreSame(stage.Emitter, stage.Pointed);
            Assert.AreEqual(before, stage.Panel.LevelPickCount);
        });

    [TestMethod]
    public void OnlyWhereAClickSelects_TheBoxShows()
        => WithEmitter(static stage =>
        {
            Assert.AreSame(stage.Emitter, PointAgain());

            // With Alt, a click picks the kind of the object.
            stage.Keys.Hold(alt: true);
            Assert.IsNull(PointAgain());
            stage.Keys.Hold(shift: true);
            Assert.AreSame(stage.Emitter, PointAgain());
            stage.Keys.Hold();

            // A drag that begins beside the emitter.
            Send(stage.Panel, LeftDown, 1, stage.Beside);
            Send(stage.Panel, MouseMove, 1, stage.InBox);
            Assert.IsNull(stage.Pointed);
            Send(stage.Panel, LeftUp, 0, stage.InBox);

            // An object brush goes on past the objects, and a click with a tool of the sectors selects them.
            stage.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Brush });
            Assert.AreSame(stage.Emitter, PointAgain());
            stage.Workspace.Modes.SwitchMode(EditorMode.ObjectPlacement);
            stage.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Brush });
            Assert.IsNull(PointAgain());
            stage.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection });
            Assert.AreSame(stage.Emitter, PointAgain());

            stage.Panel.ShowMoveables = false;
            stage.Frame();
            Assert.IsNull(PointAgain());

            ObjectInstance? PointAgain()
            {
                stage.Move(stage.Beside);
                stage.Move(stage.InBox);
                return stage.Pointed;
            }
        });

    [TestMethod]
    public void AModelThatGoesOrComesUnderThePointer_AsksForOneMoreFrame()
        => WithEmitter(static stage =>
        {
            stage.Panel.ShowParticleEffects = false;
            stage.Frame();
            stage.Move(stage.InBox);
            Assert.IsNull(stage.Pointed);

            stage.Panel.ShowParticleEffects = true;
            Assert.IsTrue(stage.AsksAgain(), "The first frame leaves out the model.");
            Assert.AreSame(stage.Emitter, stage.Pointed);
            Assert.IsFalse(stage.AsksAgain());

            stage.Panel.ShowParticleEffects = false;
            Assert.IsTrue(stage.AsksAgain());
            Assert.IsNull(stage.Pointed);
            Assert.IsFalse(stage.AsksAgain());
        });

    private static void WithEmitter(Action<Stage> test)
        => WithView((workspace, panel, keys) =>
        {
            workspace.Level.Settings.GameVersion = TRVersion.Game.TR4;
            workspace.Level.Settings.Wads.Clear();
            workspace.Level.Settings.Wads.Add(InMemoryWad.Create(CreateWad(workspace.Level.Settings)));
            panel.ShowMoveables = true;
            panel.ShowParticleEffects = true;
            panel.AnimateTexturesAndEffects = false;
            panel.ShowAllRooms = false;
            panel.ShowPortals = false;

            var emitter = new MoveableInstance { WadObjectId = new WadMoveableId(143), Position = new Vector3(6.0f * Level.SectorSizeUnit, 1200.0f, 6.0f * Level.SectorSizeUnit) };
            _ = workspace.Room.AddObject(workspace.Level, emitter);

            var device = new RecordingDevice();
            var renderer = new LevelRenderer(device, (WadSceneGeometry)typeof(LevelPanel).GetField("_wadGeometry", Fields)!.GetValue(panel)!);
            typeof(LevelPanel).GetField("_levelRenderer", Fields)!.SetValue(panel, renderer);

            var stage = new Stage(workspace, panel, keys, emitter, device);
            stage.Frame();
            test(stage);
        });

    // A triangle that covers one corner of the bounds of the model, seen from above, and a sprite of fire.
    private static Wad2 CreateWad(LevelSettings settings)
    {
        var texture = new TextureArea { Texture = new WadTexture(ImageC.CreateNew(4, 4)), DoubleSided = true, TexCoord1 = new(4.0f, 0.0f), TexCoord2 = new(4.0f, 4.0f) };
        var model = new WadMoveable(new WadMoveableId(143));

        model.Bones.Add(new WadBone
        {
            Mesh = new WadMesh
            {
                VertexPositions = [new(-200, -100, -200), new(200, 100, -200), new(-200, 100, 200)], VertexNormals = [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY],
                Polys = [new WadPolygon { Shape = WadPolygonShape.Triangle, Index0 = 0, Index1 = 2, Index2 = 1, Texture = texture }]
            }
        });

        var fire = new WadSpriteSequence(new WadSpriteSequenceId(settings.Engine.Objects.Emitters.FireSprites));
        fire.Sprites.Add(new WadSprite { Texture = new WadTexture(ImageC.CreateNew(16, 16)) });

        var wad = new Wad2 { GameVersion = settings.GameVersion };
        wad.Moveables.Add(model.Id, model);
        wad.SpriteSequences.Add(fire.Id, fire);
        return wad;
    }

    private sealed record Stage(Workspace Workspace, LevelPanel Panel, PostedKeys Keys, MoveableInstance Emitter, RecordingDevice Device)
    {
        public Room Room => Workspace.Room;

        /// <summary>Gets a pixel over the box of the emitter, but beside the triangle of its model.</summary>
        public nint InBox => At(new Vector3(130.0f, 0.0f, 130.0f));

        public nint OnModel => At(new Vector3(-100.0f, 0.0f, -100.0f));

        public nint Beside => ViewportStage.At(Panel, Room, 9, 9);

        /// <summary>Gets the object that is marked under the pointer in the next frame.</summary>
        public ObjectInstance? Pointed
            => ((RenderScene)typeof(LevelPanel).GetMethod("CreateScene", Fields)!.Invoke(Panel, [Array.Empty<TombLib.Rendering.Graphics.Text.TextLabel>(), null, null])!).PointedObject;

        public nint At(Vector3 place)
            => ViewportStage.At(Panel, Emitter.WorldPosition + place);

        public void Move(nint place)
            => Send(Panel, MouseMove, 0, place);

        public void Click(nint place)
        {
            Move(place);
            Send(Panel, LeftDown, 1, place);
            Send(Panel, LeftUp, 0, place);
        }

        public void Frame()
            => typeof(LevelPanel).GetMethod("DrawLevel", Fields)!.CreateDelegate<Action<ICommandList>>(Panel)(Device);

        /// <summary>Asks for the frame of an animation, as the timer does.</summary>
        public void GoOn()
            => typeof(LevelPanel).GetMethod("RedrawAnimations", Fields)!.CreateDelegate<Action>(Panel)();

        /// <summary>Draws a frame after a change, and tells whether it asks for another one.</summary>
        public bool AsksAgain()
        {
            Panel.Invalidate();
            Pending = false;
            Frame();
            return Pending;
        }

        public int CountFrames(params nint[] places)
        {
            int count = 0;

            foreach (nint place in places)
            {
                Pending = false;
                Move(place);
                count += Pending ? 1 : 0;
            }

            return count;
        }

        private bool Pending
        {
            get => (bool)typeof(RenderingPanel).GetField("_renderPending", Fields)!.GetValue(Panel)!;
            set => typeof(RenderingPanel).GetField("_renderPending", Fields)!.SetValue(Panel, value);
        }
    }
}
