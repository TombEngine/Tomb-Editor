using System.Numerics;
using TombEditor.Viewport;
using TombLib.LevelData;

namespace TombEditor.Tests.Viewport;

/// <summary>
/// The trail of the pointer in the 3D view: the place where it is or left the view, and the place where it rested, which is kept when the pointer crosses the view on its way to another
/// window.
/// </summary>
[TestClass]
public sealed class PointerTrailTests
{
    private static readonly Vector2 s_first = new(100.0f, 80.0f);
    private static readonly Vector2 s_edge = new(399.0f, 90.0f);

    private readonly Clock _clock = new();
    private readonly Room _room = new(Level.CreateSimpleLevel(), 4, 4, Vector3.One, "Shown");

    [TestMethod]
    public void NothingIsKnownBeforeThePointerCame()
    {
        var trail = new PointerTrail(_clock);

        Assert.IsNull(trail.GetLast(View(1)));
        Assert.IsNull(trail.GetRest(View(1)));

        trail.Leave(View(1));

        Assert.IsNull(trail.GetLast(View(1)));
    }

    [TestMethod]
    public void ThePlaceOfTheRestIsKeptWhileThePointerCrossesTheViewAndLeavesIt()
    {
        var trail = new PointerTrail(_clock);

        trail.Move(s_first, View(1));
        Assert.IsNull(trail.GetRest(View(1)), "A pointer that only passes does not rest.");

        _clock.Advance(2.0);
        Assert.AreEqual(s_first, trail.GetRest(View(1))?.Pixel);
        Assert.IsTrue(trail.GetRest(View(1))?.Inside);

        DateTimeOffset came = _clock.Now - TimeSpan.FromSeconds(2.0);

        trail.Move(new Vector2(250.0f, 85.0f), View(1));
        _clock.Advance(0.05);
        trail.Move(s_edge, View(1));
        _clock.Advance(0.05);
        trail.Leave(View(1));
        _clock.Advance(30.0);

        Assert.AreEqual((s_edge, false), (trail.GetLast(View(1))?.Pixel, trail.GetLast(View(1))?.Inside));
        Assert.AreEqual((s_first, false), (trail.GetRest(View(1))?.Pixel, trail.GetRest(View(1))?.Inside));
        Assert.AreEqual(came, trail.GetRest(View(1))?.Time);

        // The pointer comes back: the time that it was away is no rest at the edge.
        trail.Move(new Vector2(390.0f, 95.0f), View(1));

        Assert.AreEqual(s_first, trail.GetRest(View(1))?.Pixel);
    }

    [TestMethod]
    public void AClickMarksAPlace_AndANewLevelForgetsIt()
    {
        var trail = new PointerTrail(_clock);

        trail.Press(s_first, View(1));
        trail.Move(s_edge, View(1));

        Assert.AreEqual(s_first, trail.GetRest(View(1))?.Pixel);

        trail.Clear();

        Assert.IsNull(trail.GetLast(View(1)));
        Assert.IsNull(trail.GetRest(View(1)));
    }

    [TestMethod]
    public void APointerInTheViewPointsIntoWhatItShowsNow_AndOneThatLeftKeepsWhatItShowedThen()
    {
        var trail = new PointerTrail(_clock);

        trail.Move(s_first, View(1));
        Assert.AreEqual(View(2), trail.GetLast(View(2))?.View, "The user zoomed with the wheel over the place.");

        trail.Leave(View(2));

        Assert.AreEqual(View(2), trail.GetLast(View(3))?.View);
        Assert.IsFalse(trail.GetLast(View(3))?.View.LooksLike(View(3)));
    }

    private ViewSnapshot View(float camera)
        => new(Matrix4x4.CreateTranslation(camera, 0.0f, 0.0f), 400, 300, _room, 0);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; private set; } = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        public void Advance(double seconds)
            => Now += TimeSpan.FromSeconds(seconds);

        public override DateTimeOffset GetUtcNow()
            => Now;
    }
}
