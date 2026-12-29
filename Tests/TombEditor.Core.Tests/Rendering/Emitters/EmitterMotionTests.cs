using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using TestSupport;
using TombEditor.Rendering;
using TombEditor.Rendering.Emitters;
using TombEditor.Rendering.Particles;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Wad;

namespace TombEditor.Core.Tests.Rendering.Emitters;

/// <summary>When the emitters ask the view for its next picture, and that they let go of a level that was closed.</summary>
[TestClass]
public sealed class EmitterMotionTests
{
    private const int LongPause = 120 << 4;

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, EmitterKind.Flame, 0)]
    [DataRow(TRVersion.Game.TR3, EmitterKind.FlameGrid, 0)]
    [DataRow(TRVersion.Game.TR3, EmitterKind.SideFlame, 0)]
    [DataRow(TRVersion.Game.TR3, EmitterKind.Steam, 0)]
    [DataRow(TRVersion.Game.TR4, EmitterKind.Flame, -3)]
    [DataRow(TRVersion.Game.TR4, EmitterKind.Flame, -83)]
    [DataRow(TRVersion.Game.TR4, EmitterKind.TorchFlame, 2)]
    [DataRow(TRVersion.Game.TR4, EmitterKind.FlameGrid, 0)]
    [DataRow(TRVersion.Game.TR4, EmitterKind.Steam, 8)]
    [DataRow(TRVersion.Game.TR4, EmitterKind.Steam, 8 + LongPause)]
    [DataRow(TRVersion.Game.TR4, EmitterKind.Steam, -8)]
    [DataRow(TRVersion.Game.TR5, EmitterKind.Flame, -83)]
    [DataRow(TRVersion.Game.TR5, EmitterKind.Steam, 8)]
    [DataRow(TRVersion.Game.TR5, EmitterKind.Steam, 8 + LongPause)]
    [DataRow(TRVersion.Game.TR5, EmitterKind.WhiteSmoke, 111)]
    [DataRow(TRVersion.Game.TombEngine, EmitterKind.Flame, -80)]
    [DataRow(TRVersion.Game.TombEngine, EmitterKind.WhiteSmoke, LongPause)]
    [DataRow(TRVersion.Game.TombEngine, EmitterKind.BlackSmoke, LongPause)]
    [DataRow(TRVersion.Game.TombEngine, EmitterKind.Steam, -LongPause)]
    public void AnEmitterInTheViewAlwaysAsksForTheNextPicture(TRVersion.Game game, EmitterKind kind, int ocb)
    {
        using var view = new View(game, kind, ocb);
        int stopped = Enumerable.Range(0, 400).Count(tick => view.Draw(tick) != GetStart(tick + 1));

        Assert.AreEqual(0, stopped, "Ticks after which the view does not ask for the next one.");
    }

    [TestMethod]
    public void AJetGoesOnAfterAPauseThatShowsNothing()
    {
        // Without the sprites of the plain fire, nothing burns in the pauses of the jet.
        using var view = new View(TRVersion.Game.TombEngine, EmitterKind.Flame, -80);
        view.RemoveSprites(view.Made.Rules.FireSprites);

        Assert.IsTrue(Enumerable.Range(0, 400).All(tick => view.Draw(tick) is not null));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, EmitterKind.TorchFlame, -3, DisplayName = "A flip of the rooms")]
    [DataRow(TRVersion.Game.TR4, EmitterKind.FlameGrid, 2, DisplayName = "Lightning")]
    [DataRow(TRVersion.Game.TR5, EmitterKind.TorchFlame, 2, DisplayName = "Only a light")]
    [DataRow(TRVersion.Game.TR5, EmitterKind.Steam, 12 + LongPause, DisplayName = "A jet that never starts")]
    [DataRow(TRVersion.Game.TR5, EmitterKind.Steam, -8, DisplayName = "A jet of another kind")]
    public void AnEmitterThatNeverShowsAnythingAsksForNoPicture(TRVersion.Game game, EmitterKind kind, int ocb)
    {
        using var view = new View(game, kind, ocb);
        AssertRests(view);
    }

    [TestMethod]
    public void BubblesAskForNoPicture()
    {
        using var view = new View(TRVersion.Game.TombEngine, EmitterKind.Steam, LongPause);
        view.Room.Properties.Type = RoomType.Water;
        AssertRests(view);
    }

    [TestMethod]
    [DataRow(EmitterKind.Flame, 0, true)]
    [DataRow(EmitterKind.TorchFlame, 0, true)]
    [DataRow(EmitterKind.Flame, -2, false)]
    [DataRow(EmitterKind.FlameGrid, 0, false)]
    [DataRow(EmitterKind.WhiteSmoke, LongPause, false)]
    public void AnEmitterWhoseSpritesAreMissingAsksForNoPicture(EmitterKind kind, int ocb, bool isOfFire)
    {
        // Tomb Engine has the sprites of the plain fires and those of the jets and the smoke in two places.
        using var view = new View(TRVersion.Game.TombEngine, kind, ocb);
        view.RemoveSprites(isOfFire ? view.Made.Rules.FireSprites : view.Made.Rules.SparkSprites);
        AssertRests(view);
    }

    [TestMethod]
    public void NothingAsksWithTheSwitchOffOrWithoutATime()
    {
        using var view = new View(TRVersion.Game.TR4, EmitterKind.Steam, 8 + LongPause);

        Assert.IsTrue(Enumerable.Range(0, 100).All(tick => view.Draw(tick, shows: false) is null));
        Assert.IsNull(view.Draw(null));
    }

    [TestMethod]
    public void AStrongJetShowsAlthoughItsEmitterIsFarBesideTheView()
    {
        // The steam of Tomb Raider V blows up to five sectors far.
        using var view = new View(TRVersion.Game.TR5, EmitterKind.Steam, 8, rotationY: 270.0f);
        Vector3 place = view.Room.WorldPos + view.Room.GetLocalCenter();
        view.Camera = new ArcBallCamera(place + new Vector3(4500.0f, 0.0f, 0.0f), 0.0f, 0.0f, -1.57f, 1.57f, 1500.0f, 10.0f, 100000.0f, 1.0f);

        int drawn = Enumerable.Range(0, 100).Count(tick =>
        {
            view.Device.Clear();
            view.Draw(tick);
            return view.Device.Drawn.Any(static name => name.StartsWith("Emitter", StringComparison.Ordinal));
        });

        Assert.IsTrue(drawn > 30, $"{drawn} pictures of 100 show the steam.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void NothingIsFurtherFromItsEmitterThanTheCutAtTheEdgeOfTheViewAllows(TRVersion.Game game)
    {
        var level = new EmitterLevel(game);
        Room room = level.AddRoom(6, 6);

        foreach (EmitterKind kind in level.Rules.Slots.Values)
        {
            foreach (int ocb in new[] { 0, 1, 2, 3, 8, 12, 33, 111, 123, 8 + (45 << 4), -1, -2, -3, -7, -8, -80 })
            {
                // In Tomb Engine, the tilt turns a jet up, where nothing slows down the smoke.
                foreach (float rotationX in new[] { 0.0f, -90.0f })
                {
                    MoveableInstance emitter = level.Add(room, kind, room.GetLocalCenter(), ocb, 45.0f);
                    emitter.RotationX = rotationX;

                    if (EmitterLook.Of(emitter) is not { } look)
                        continue;

                    List<Particle> particles = [];

                    // A waterfall has particles of every age at every time, and here it falls as deep as the game looks.
                    if (look.Waterfall is not null)
                        WaterfallParticles.AddTo(particles, look, [WaterfallFalls.MaxDepth], WaterfallFalls.MaxDepth, 1.0f, 500, 1234);

                    for (int tick = 0; tick < 1500 && look.Waterfall is null; tick++)
                        EmitterParticles.AddTo(particles, level.Rules.Style, look, tick, 1234);

                    float reach = particles.Max(particle => (look.Offset + particle.Position).Length() + (particle.Width / 2.0f));
                    Assert.IsTrue(reach <= VisibleEmitters.GetReach(level.Rules.Style, kind, (short)ocb), $"{kind} {ocb} {rotationX}: {reach}");
                }
            }
        }
    }

    [TestMethod]
    [DataRow(false, false, DisplayName = "Right after it was told so")]
    [DataRow(true, false, DisplayName = "Right after it was told so, while everything moved")]
    [DataRow(true, true, DisplayName = "After a picture of a next level without the sprites")]
    public void TheRendererLetsGoOfAClosedLevel(bool moves, bool drawsNext)
    {
        var device = new RecordingDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        WeakReference closed = DrawLevel(device, renderer, moves, hasSprites: true);

        renderer.InvalidateAllRooms();

        if (drawsNext)
            DrawLevel(device, renderer, moves, hasSprites: false);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(closed.IsAlive);
    }

    // No local of the test may hold the level, so this is a call of its own.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference DrawLevel(RecordingDevice device, LevelRenderer renderer, bool moves, bool hasSprites)
    {
        var view = new View(TRVersion.Game.TR4, EmitterKind.Flame, 0, hasSprites, 0.0f, device, renderer);
        view.Draw(moves ? 0 : null);
        return new WeakReference(view.Made.Level);
    }

    private static void AssertRests(View view)
        => Assert.IsTrue(Enumerable.Range(0, 100).All(tick => view.Draw(tick) is null));

    private static TimeSpan GetStart(int tick)
        => EmitterParticles.GetStart(tick);

    /// <summary>One emitter in the middle of the view, drawn without a graphics card.</summary>
    private sealed class View : IDisposable
    {
        private readonly LevelRenderer _renderer;

        public View(TRVersion.Game game, EmitterKind kind, int ocb, bool hasSprites = true, float rotationY = 0.0f, RecordingDevice? device = null, LevelRenderer? renderer = null)
        {
            Made = new EmitterLevel(game, hasSprites);
            Room = Made.AddRoom(6, 6);
            Made.Add(Room, kind, Room.GetLocalCenter(), ocb, rotationY);

            Device = device ?? new RecordingDevice();
            _renderer = renderer ?? new LevelRenderer(Device, new WadSceneGeometry());
            Camera = new ArcBallCamera(Room.WorldPos + Room.GetLocalCenter(), 0.0f, 0.0f, -1.57f, 1.57f, 4096.0f, 10.0f, 100000.0f, 1.0f);
        }

        public EmitterLevel Made { get; }

        public Room Room { get; }

        public RecordingDevice Device { get; }

        public Camera Camera { get; set; }

        public void RemoveSprites(uint slot)
            => Made.Level.Settings.Wads[0].Wad!.SpriteSequences.Remove(new WadSpriteSequenceId(slot));

        /// <summary>Draws a picture and gets the time at which the next one is wanted.</summary>
        public TimeSpan? Draw(int? tick, bool shows = true)
        {
            var scene = new RenderScene(Made.Level, Camera, new System.Drawing.Size(64, 64), Camera.GetViewProjectionMatrix(64.0f, 64.0f), Room, SectorRegion.Empty, default, default,
                new SectorColoringInfo(new ColorScheme()), false, false, false, false, true, true, true, true, true, false, true, EditorMode.FaceEdit, 10.0f,
                animationTime: tick is { } time ? GetStart(time) : null, showFlamesAndSmoke: shows);

            _renderer.RenderFrame(Device, scene, [Room]);
            return _renderer.NextAnimationChange;
        }

        public void Dispose()
            => _renderer.Dispose();
    }
}
