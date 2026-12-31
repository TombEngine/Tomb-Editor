using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using TestSupport;
using TombEditor.Rendering;
using TombEditor.Rendering.Emitters;
using TombEditor.Rendering.Particles;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Wad;

namespace TombEditor.Core.Tests.Rendering.Emitters;

/// <summary>The model of an emitter is left out while its effect shows, and never without it. A box takes its place for the selection and for the pointer.</summary>
[TestClass]
public sealed class EmitterModelTests
{
    private const float Sector = Level.SectorSizeUnit;
    private const int LongPause = 120 << 4;
    private const uint Green = 0xFF00FF00u;
    private const uint Selected = 0xFF0000FFu;

    // The arms of the cross of the wad, with the unit that a pose adds.
    private static readonly Vector3 s_cross = new(91.0f);

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheEffectOfEveryEmitterTakesThePlaceOfItsModel(TRVersion.Game game)
    {
        foreach (EmitterKind kind in new EmitterLevel(game).Rules.Slots.Values)
        {
            using var view = new View(game, kind);

            view.Draw(tick: null, shows: false);
            Assert.AreEqual(1, view.Models, $"{kind} with the switch off");

            view.Draw(tick: null);
            Assert.AreEqual((0, true), (view.Models, view.HasEffect), $"{kind} without a time");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, EmitterKind.SideFlame, 0)]
    [DataRow(TRVersion.Game.TR4, EmitterKind.Flame, -83)]
    [DataRow(TRVersion.Game.TR4, EmitterKind.Steam, 8 + LongPause)]
    [DataRow(TRVersion.Game.TombEngine, EmitterKind.Flame, -80)]
    public void AModelDoesNotBlinkInThePausesOfItsJet(TRVersion.Game game, EmitterKind kind, int ocb)
    {
        using var view = new View(game, kind, ocb);
        Assert.IsTrue(Enumerable.Range(0, 400).All(tick => view.Draw(tick).Models == 0));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, EmitterKind.TorchFlame, -3, DisplayName = "A flip of the rooms")]
    [DataRow(TRVersion.Game.TR4, EmitterKind.FlameGrid, 2, DisplayName = "Lightning")]
    [DataRow(TRVersion.Game.TR5, EmitterKind.TorchFlame, 2, DisplayName = "Only a light")]
    [DataRow(TRVersion.Game.TR5, EmitterKind.Steam, 12 + LongPause, DisplayName = "A jet that never starts")]
    public void AnOcbThatShowsNothingKeepsTheModel(TRVersion.Game game, EmitterKind kind, int ocb)
    {
        using var view = new View(game, kind, ocb);
        Assert.AreEqual((1, false), (view.Draw(0).Models, view.HasEffect));
    }

    [TestMethod]
    public void BubblesInTheWaterKeepTheModel()
    {
        using var view = new View(TRVersion.Game.TombEngine, EmitterKind.Steam);
        view.Room.Properties.Type = RoomType.Water;
        Assert.AreEqual(1, view.Draw(0).Models);
    }

    [TestMethod]
    [DataRow(EmitterKind.Flame, 0, true)]
    [DataRow(EmitterKind.Flame, -2, false)]
    [DataRow(EmitterKind.WhiteSmoke, 0, false)]
    public void WithoutTheSpritesOfItsEffectAnEmitterKeepsItsModel(EmitterKind kind, int ocb, bool isOfFire)
    {
        using var view = new View(TRVersion.Game.TombEngine, kind, ocb);
        view.Made.Level.Settings.Wads[0].Wad!.SpriteSequences.Remove(new WadSpriteSequenceId(isOfFire ? view.Made.Rules.FireSprites : view.Made.Rules.SparkSprites));
        Assert.AreEqual((1, false), (view.Draw(0).Models, view.HasEffect));

        using var empty = new View(TRVersion.Game.TombEngine, kind, ocb, hasSprites: false);
        Assert.AreEqual(1, empty.Draw(0).Models);
    }

    [TestMethod]
    public void AWaterfallInsideAWallKeepsItsModel()
    {
        using var view = new View(TRVersion.Game.TombEngine, EmitterKind.Waterfall);
        view.Emitter.Position = new Vector3(0.5f * Sector, 1000.0f, 0.5f * Sector);
        Assert.AreEqual((1, false), (view.Draw(0).Models, view.HasEffect));
    }

    [TestMethod]
    public void OnlyTheNearestEmittersOfAFrameLoseTheirModel()
    {
        const int More = 7;
        using var view = new View(TRVersion.Game.TR4, EmitterKind.Flame);

        for (int number = 1; number < VisibleEmitters.Limit + More; number++)
            view.Made.Add(view.Room, EmitterKind.Flame, view.Emitter.Position + new Vector3(number * 10.0f, 0.0f, number));

        Assert.AreEqual(More, view.Draw(0).Models);
    }

    // The effect fades between 30 and 40 sectors. In every distance the model, the effect or both are there.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    public void FarAwayTheModelComesBackBeforeTheEffectIsGone(TRVersion.Game game)
    {
        using var view = new View(game, EmitterKind.Flame);

        for (float sectors = 28.0f; sectors < 44.0f; sectors += 0.5f)
        {
            view.SetDistance(sectors * Sector);
            view.Draw(0);

            // Between them there is a place for rounding.
            if (sectors is not (35.0f or 40.0f))
                Assert.AreEqual((sectors > 35.0f ? 1 : 0, sectors < 40.0f), (view.Models, view.HasEffect), $"{sectors} sectors");
        }
    }

    // Black light adds nothing to the picture. Dark flies take light away.
    [TestMethod]
    [DataRow(EmitterKind.Steam, 0, 0.0f, 1)]
    [DataRow(EmitterKind.Flame, 0, 0.0f, 1)]
    [DataRow(EmitterKind.Flame, -2, 0.0f, 1)]
    [DataRow(EmitterKind.Flame, -2, 0.3f, 0)]
    [DataRow(EmitterKind.Fireflies, 0, 0.0f, 1)]
    [DataRow(EmitterKind.Fireflies, -4, 0.0f, 0)]
    [DataRow(EmitterKind.Waterfall, 2, 0.0f, 1)]
    [DataRow(EmitterKind.Waterfall, 2, 0.3f, 0)]
    public void AnEffectThatIsColoredBlackKeepsTheModel(EmitterKind kind, int ocb, float shade, int models)
    {
        using var view = new View(TRVersion.Game.TombEngine, kind, ocb);
        view.Emitter.Color = new Vector3(shade);
        Assert.AreEqual(models, view.Draw(0).Models);
    }

    // A dark red takes the light of the flames, also of the small ones in the pauses of a jet. Their smoke shows nearby only.
    [TestMethod]
    [DataRow(0, 15.0f, 0.2f, 0)]
    [DataRow(0, 17.0f, 0.2f, 1)]
    [DataRow(0, 17.0f, 0.4f, 1)]
    [DataRow(0, 17.0f, 0.6f, 0)]
    [DataRow(-80, 15.0f, 0.2f, 0)]
    [DataRow(-80, 17.0f, 0.2f, 1)]
    public void ADarkFireFarAwayKeepsTheModel(int ocb, float sectors, float red, int models)
    {
        using var view = new View(TRVersion.Game.TombEngine, EmitterKind.Flame);
        view.Emitter.Ocb = (short)ocb;
        view.Emitter.Color = new Vector3(red * 2.0f, 0.0f, 0.0f);
        view.SetDistance(sectors * Sector);
        Assert.AreEqual(models, view.Draw(0).Models);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-4)]
    public void FliesTooFarAwayToSeeKeepTheModel(int ocb)
    {
        using var view = new View(TRVersion.Game.TombEngine, EmitterKind.Fireflies, ocb);

        view.SetDistance(15.0f * Sector);
        Assert.AreEqual(0, view.Draw(0).Models);

        view.SetDistance(17.0f * Sector);
        Assert.AreEqual((1, true), (view.Draw(0).Models, view.HasEffect));
    }

    [TestMethod]
    public void ASelectedEmitterWithoutItsModelHasABoxInsteadOfTheTint()
    {
        using var view = new View(TRVersion.Game.TR4, EmitterKind.Flame) { HasServiceObjects = false };

        AssertNoBox(view.Draw(0));

        view.Highlighted = HighlightedObjects.Create(view.Emitter);
        view.Draw(0);
        Assert.AreEqual(0, view.Models);
        AssertBox(view, Selected, s_cross);

        // Of a group too, and the box turns with the object.
        view.Highlighted = HighlightedObjects.Create(new ObjectGroup([view.Emitter]));
        view.Emitter.RotationY = 45.0f;
        view.Draw(0);
        AssertBox(view, Selected, s_cross);

        // With the switch off, the model has the tint.
        view.Draw(0, shows: false);
        Assert.AreEqual(1, view.Models);
        AssertNoBox(view);

        // The lighting mode can hide the selection. A picture without helpers has none.
        view.HidesSelection = true;
        AssertNoBox(view.Draw(0));
    }

    [TestMethod]
    public void WithAllBoundingBoxesAnEmitterStillHasOneBox()
    {
        using var view = new View(TRVersion.Game.TR4, EmitterKind.Flame) { ShowsBoxes = true };

        AssertBox(view.Draw(0), Green, s_cross);
        view.Pointed = view.Emitter;
        AssertBox(view.Draw(0), View.PointedColor, s_cross);
        view.Highlighted = HighlightedObjects.Create(view.Emitter);
        AssertBox(view.Draw(0), Selected, s_cross);
    }

    [TestMethod]
    public void TheBoxUnderThePointerShowsOnlyWithoutTheModel()
    {
        using var view = new View(TRVersion.Game.TR4, EmitterKind.Flame) { Pointed = null };
        view.Pointed = view.Emitter;

        AssertBox(view.Draw(0), View.PointedColor, s_cross);
        AssertNoBox(view.Draw(0, shows: false));
    }

    [TestMethod]
    [DataRow(200.0f, 90.0f, 80.0f, 100.0f, 45.0f, 40.0f, DisplayName = "The box of the animation")]
    [DataRow(200.0f, 0.0f, 80.0f, 100.0f, 32.0f, 40.0f, DisplayName = "A flat box gets a least size")]
    [DataRow(0.0f, 0.0f, 0.0f, 91.0f, 91.0f, 91.0f, DisplayName = "Without a size, the bounds of the model")]
    [DataRow(200.0f, -60.0f, 80.0f, 91.0f, 91.0f, 91.0f, DisplayName = "Turned inside out, the bounds of the model")]
    public void TheBoxIsThatOfTheAnimation_AndAlwaysHasASize(float x, float y, float z, float halfX, float halfY, float halfZ)
    {
        using var view = new View(TRVersion.Game.TR4, EmitterKind.Flame);
        view.Highlighted = HighlightedObjects.Create(view.Emitter);
        view.SetAnimationBox(new BoundingBox(new Vector3(-x, -y, -z) / 2.0f, new Vector3(x, y, z) / 2.0f));

        AssertBox(view.Draw(0), Selected, new Vector3(halfX, halfY, halfZ));
    }

    [TestMethod]
    public void AModelWithoutAFaceHasASmallBox()
    {
        using var view = new View(TRVersion.Game.TR4, EmitterKind.Flame);
        view.Highlighted = HighlightedObjects.Create(view.Emitter);
        view.ReplaceMesh(new WadMesh());

        AssertBox(view.Draw(0), Selected, new Vector3(32.0f));
    }

    [TestMethod]
    public void ARayHitsTheBoxThatIsDrawn_AndOnlyWhileTheModelIsLeftOut()
    {
        using var view = new View(TRVersion.Game.TR4, EmitterKind.Flame);
        LevelSettings settings = view.Made.Level.Settings;
        HiddenModels hidden = view.Renderer.HiddenModels;

        // Beside the three thin arms, but in the box. The box is turned with the object.
        view.Emitter.RotationY = 45.0f;
        Vector3 inBox = Vector3.Transform(new Vector3(60.0f, 60.0f, -91.0f), view.Emitter.GameObjectMatrix);
        Vector3 outside = Vector3.Transform(new Vector3(95.0f, 60.0f, -91.0f), view.Emitter.GameObjectMatrix);
        Vector3 way = Vector3.TransformNormal(Vector3.UnitZ, view.Emitter.GameObjectMatrix);
        var ray = new Ray(inBox - (way * 1000.0f), way);

        float ofModel = float.PositiveInfinity;
        Assert.IsFalse(view.Geometry.TryPick(settings.WadTryGetMoveable(view.Emitter.WadObjectId)!, settings, view.Emitter.GameObjectMatrix, ray, ref ofModel));

        view.Draw(0, shows: false);
        Assert.IsNull(Pick(ray));

        view.Draw(0);
        Assert.IsTrue(hidden.HasChanged && hidden.IsAnyHit(settings, ray));
        Assert.AreEqual(1000.0f, Pick(ray)!.Value, 0.1f);
        Assert.IsNull(Pick(new Ray(outside - (way * 1000.0f), way)));
        Assert.IsNull(Pick(ray, nearest: 999.0f), "Something else is nearer.");
        Assert.IsNull(Pick(new Ray(inBox + way, way)), "The viewer is in the box.");
        Assert.IsNull(Pick(new Ray(inBox - way, -way)), "The box is behind the viewer.");

        view.Draw(0);
        Assert.IsFalse(hidden.HasChanged);

        // After a change of the wads the next frame decides again.
        view.Renderer.InvalidateAllRooms();
        Assert.IsNull(Pick(ray));

        float? Pick(Ray ray, float nearest = float.PositiveInfinity)
            => hidden.TryPick(view.Emitter, settings, ray, ref nearest) ? nearest : null;
    }

    private static void AssertNoBox(View view)
        => Assert.AreEqual(0, view.Lines.Length);

    // One box round the middle of the model, whose corners are where the object has them.
    private static void AssertBox(View view, uint color, Vector3 half)
    {
        Assert.AreEqual(24, view.Lines.Length, "The ends of the twelve edges of one box.");
        Assert.IsTrue(Matrix4x4.Invert(view.Emitter.GameObjectMatrix, out Matrix4x4 toModel));

        foreach (LineEnd end in view.Lines)
        {
            Vector3 corner = Vector3.Abs(Vector3.Transform(end.Position, toModel));
            Assert.IsTrue(Vector3.Distance(corner, half) < 0.1f, $"{corner}");
            Assert.AreEqual(color, end.Color);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private readonly record struct LineEnd(Vector3 Position, uint Color);

    /// <summary>One emitter in the middle of the view, drawn without a graphics card.</summary>
    private sealed class View : IDisposable
    {
        public const uint PointedColor = 0xA0FFFFFFu;

        private readonly RecordingDevice _device = new();
        private Camera _camera = null!;

        public View(TRVersion.Game game, EmitterKind kind, int ocb = 0, bool hasSprites = true)
        {
            Made = new EmitterLevel(game, hasSprites);
            Room = Made.AddRoom(6, 6);
            Emitter = Made.Add(Room, kind, Room.GetLocalCenter(), ocb);
            Renderer = new LevelRenderer(_device, Geometry);
            SetDistance(4096.0f);
        }

        public EmitterLevel Made { get; }

        public Room Room { get; }

        public MoveableInstance Emitter { get; }

        public WadSceneGeometry Geometry { get; } = new();

        public LevelRenderer Renderer { get; }

        public HighlightedObjects? Highlighted { get; set; }

        public PositionBasedObjectInstance? Pointed { get; set; }

        public bool ShowsBoxes { get; set; }

        public bool HidesSelection { get; set; }

        public bool HasServiceObjects { get; set; } = true;

        /// <summary>Gets the number of models that the last frame drew. Each one has a matrix and two colors.</summary>
        public int Models
            => _device.Written("ObjectInstances").Length / 96;

        public bool HasEffect
            => _device.Drawn.Any(static name => name.StartsWith("Emitter", StringComparison.Ordinal));

        public LineEnd[] Lines
            => MemoryMarshal.Cast<byte, LineEnd>(_device.Written("EditorGeometryVertices")).ToArray();

        public void SetDistance(float distance)
            => _camera = new ArcBallCamera(Room.WorldPos + Room.GetLocalCenter(), 0.0f, 0.0f, -1.57f, 1.57f, distance, 10.0f, 100000.0f, 1.0f);

        public void SetAnimationBox(BoundingBox box)
        {
            var animation = new WadAnimation();
            animation.KeyFrames.Add(new WadKeyFrame { BoundingBox = box });
            Made.Level.Settings.WadTryGetMoveable(Emitter.WadObjectId)!.Animations.Add(animation);
        }

        public void ReplaceMesh(WadMesh mesh)
            => Made.Level.Settings.WadTryGetMoveable(Emitter.WadObjectId)!.Bones[0].Mesh = mesh;

        public View Draw(int? tick, bool shows = true)
        {
            var scene = new RenderScene(Made.Level, _camera, new System.Drawing.Size(64, 64), _camera.GetViewProjectionMatrix(64.0f, 64.0f), Room, SectorRegion.Empty, default, default,
                new SectorColoringInfo(new ColorScheme()), false, false, false, false, true, false, false, HasServiceObjects, false, false, false, EditorMode.FaceEdit, 10.0f,
                animationTime: tick is { } time ? EmitterParticles.GetStart(time) : null, showParticleEffects: shows, highlighted: Highlighted, pointedObject: Pointed,
                showBoundingBoxes: ShowsBoxes, hideObjectSelection: HidesSelection);

            _device.Clear();
            Renderer.RenderFrame(_device, scene, [Room]);
            return this;
        }

        public void Dispose()
            => Renderer.Dispose();
    }
}
