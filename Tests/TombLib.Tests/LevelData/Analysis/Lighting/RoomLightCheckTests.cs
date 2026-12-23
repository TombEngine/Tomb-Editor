using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Lighting;

namespace TombLib.Tests.LevelData.Analysis.Lighting;

/// <summary>
/// The light estimate of a room (<see cref="RoomLightEstimate"/>) and the check built on it (<see cref="RoomLightCheck"/>): floors take the light of the baking,
/// only sun and spot lights give faces that face different ways different light, a room is flagged too dark or flat by the named thresholds unless it is meant
/// to be dark, and the sun light it suggests for a flat room gives the room the depth it promises once it is placed.
/// </summary>
[TestClass]
public class RoomLightCheckTests
{
    [TestMethod]
    public void AFloorLitOnlyByTheAmbientLightHasTheBrightnessOfTheAmbientLight_AndAPointLightBrightensTheFloorsNearItMost()
    {
        (Level _, RoomBuilder hall) = Hall(TRVersion.Game.TR4);
        RoomLightEstimate unlit = RoomLightEstimate.Of(hall.Room);

        foreach (SectorLight sector in unlit.Sectors)
            Assert.AreEqual(0.25f, sector.Brightness ?? -1.0f, 0.0001f, $"Sector ({sector.X}, {sector.Z}) has the ambient light of a new room.");

        hall.Add(new LightInstance(LightType.Point) { Position = Middle(2, 2, 512.0f), InnerRange = 1.0f, OuterRange = 3.0f });

        RoomLightEstimate lit = RoomLightEstimate.Of(hall.Room);
        float under = Brightness(lit, 2, 2);
        float near = Brightness(lit, 3, 2);
        float far = Brightness(lit, 6, 4);

        Assert.IsTrue(under > near && near > far, $"The floor under the light ({under}) is brighter than the one beside it ({near}), which is brighter than a far one ({far}).");
        Assert.AreEqual(0.25f, far, 0.0001f, "A floor out of the range of the light keeps the ambient light.");
    }

    [TestMethod]
    public void PointLightsLightEveryFaceAlike_SoTheRoomIsFlat_AndASunGivesItDepth()
    {
        (Level _, RoomBuilder hall) = Hall(TRVersion.Game.TR4);

        hall.Add(new LightInstance(LightType.Point) { Position = Middle(1, 1, 512.0f), Intensity = 1.0f, OuterRange = 2.0f });
        hall.Add(new LightInstance(LightType.Effect) { Position = Middle(6, 4, 256.0f) });

        RoomLightReport pointsOnly = RoomLightCheck.Check(RoomLightEstimate.Of(hall.Room), meantToBeDark: false);

        Assert.AreEqual(0.0f, pointsOnly.Depth, "Point and effect lights do not depend on the way a face faces.");
        CollectionAssert.AreEqual(new[] { LightingProblem.Flat }, pointsOnly.Problems.ToArray());
        Assert.AreEqual(0, pointsOnly.DirectionalLights);

        // Straight down and not blocked: the floor faces get the whole sun and the other five faces none of it.
        hall.Add(new LightInstance(LightType.Sun) { Position = Middle(3, 3, 1024.0f), RotationX = -90.0f, Intensity = 0.3f, IsObstructedByRoomGeometry = false });

        RoomLightEstimate withSun = RoomLightEstimate.Of(hall.Room);
        RoomLightReport report = RoomLightCheck.Check(withSun, meantToBeDark: false);

        Assert.AreEqual(0.3f, report.Depth, 0.001f, "The depth is the share of the sun that the facing face gets.");
        Assert.AreEqual(0, report.Problems.Count);
        Assert.IsNull(report.Suggestion);
        // A floor that no other light reaches and whose corners no wall shares: the ambient light and the whole sun.
        Assert.AreEqual(0.25f + 0.3f, Brightness(withSun, 4, 2), 0.0001f, "The sun lights the floor wherever it is, not by distance.");
    }

    [TestMethod]
    public void ADarkRoomIsTooDarkAndFlat_UnlessItIsMeantToBeDark()
    {
        (Level _, RoomBuilder hall) = Hall(TRVersion.Game.TR4);

        hall.Room.Properties.AmbientLight = new Vector3(0.1f);

        RoomLightEstimate estimate = RoomLightEstimate.Of(hall.Room);
        RoomLightReport report = RoomLightCheck.Check(estimate, meantToBeDark: false);
        RoomLightReport dark = RoomLightCheck.Check(estimate, meantToBeDark: true);

        CollectionAssert.AreEqual(new[] { LightingProblem.TooDark, LightingProblem.Flat }, report.Problems.ToArray());
        Assert.AreEqual(report.FloorSectors, report.DarkSectors);
        Assert.IsNotNull(report.Suggestion);

        Assert.AreEqual(0, dark.Problems.Count, "A room meant to be dark is neither too dark nor flat.");
        Assert.IsNull(dark.Suggestion, "A room meant to be dark gets no sun light.");
        Assert.AreEqual(report.MeanBrightness, dark.MeanBrightness, "The measures stay.");
    }

    [TestMethod]
    public void TheDarkTagMarksARoomMeantToBeDark_IgnoringCase()
    {
        (Level _, RoomBuilder hall) = Hall(TRVersion.Game.TR4);

        Assert.IsFalse(RoomLightCheck.IsTaggedDark(hall.Room));

        hall.Room.Properties.Tags.Add("crypt");
        hall.Room.Properties.Tags.Add(" Dark ");

        Assert.IsTrue(RoomLightCheck.IsTaggedDark(hall.Room));
    }

    [TestMethod]
    public void TheSuggestedSunGivesAFlatRoomTheDepthItPromises_OnceItIsPlaced()
    {
        (Level _, RoomBuilder hall) = Hall(TRVersion.Game.TR4);

        hall.Add(new LightInstance(LightType.Point) { Position = Middle(2, 2, 512.0f), Color = new Vector3(1.0f, 0.7f, 0.4f) });

        RoomLightReport flat = RoomLightCheck.Check(RoomLightEstimate.Of(hall.Room), meantToBeDark: false);
        SunSuggestion suggestion = flat.Suggestion ?? throw new AssertFailedException("A flat room gets a suggested sun.");

        Assert.IsNull(suggestion.Sun, "The room has no sun to change.");
        Assert.IsTrue(suggestion.Color.X > suggestion.Color.Z, $"The sun takes the warm tone of the room's own light: {suggestion.Color}.");
        Assert.IsTrue(suggestion.Intensity <= LightingThresholds.MaxSuggestedSunIntensity);

        hall.Add(new LightInstance(LightType.Sun)
        {
            Position = hall.Room.GetLocalCenter(),
            Color = suggestion.Color,
            Intensity = suggestion.Intensity,
            RotationY = suggestion.Heading,
            RotationX = suggestion.Tilt,
            IsObstructedByRoomGeometry = suggestion.ObstructedByGeometry
        });

        RoomLightReport placed = RoomLightCheck.Check(RoomLightEstimate.Of(hall.Room), meantToBeDark: false);

        Assert.AreEqual(suggestion.ExpectedDepth, placed.Depth, 0.0001f, "The room gets the depth the suggestion promised.");
        Assert.IsTrue(placed.Depth >= LightingThresholds.Flat, $"The room is no longer flat: {placed.Depth}.");
        Assert.AreEqual(0, placed.Problems.Count);
    }

    [TestMethod]
    public void AWeakSunIsMadeStrongerInItsOwnDirection_AndANewSunInAGrayVersionIsGray()
    {
        (Level _, RoomBuilder hall) = Hall(TRVersion.Game.TR2);
        var sun = hall.Add(new LightInstance(LightType.Sun) { Position = Middle(3, 3, 512.0f), RotationX = -30.0f, RotationY = 200.0f, Intensity = 0.02f });

        RoomLightReport weak = RoomLightCheck.Check(RoomLightEstimate.Of(hall.Room), meantToBeDark: false);
        SunSuggestion stronger = weak.Suggestion ?? throw new AssertFailedException("A room with a weak sun is flat.");

        Assert.AreSame(sun, stronger.Sun);
        Assert.AreEqual(200.0f, stronger.Heading, 0.001f);
        Assert.AreEqual(-30.0f, stronger.Tilt, 0.001f);
        Assert.IsTrue(stronger.Intensity > sun.Intensity);
        Assert.IsTrue(stronger.ExpectedDepth >= LightingThresholds.Flat, $"The stronger sun gives depth: {stronger.ExpectedDepth}.");

        hall.Room.RemoveObject(hall.Room.Level, sun);
        hall.Room.Properties.AmbientLight = new Vector3(0.6f, 0.3f, 0.1f);

        SunSuggestion added = RoomLightCheck.Check(RoomLightEstimate.Of(hall.Room), meantToBeDark: false).Suggestion
            ?? throw new AssertFailedException("A room without a sun is flat.");

        Assert.AreEqual(Vector3.One, added.Color, "TR2 lights rooms in gray, so the color of a sun does not count.");
        Assert.AreEqual(LightingThresholds.SuggestedSunHeading, added.Heading);
        Assert.AreEqual(LightingThresholds.SuggestedSunTilt, added.Tilt);
    }

    [TestMethod]
    public void WhenTheGeometryShadowsTheWholeRoomFromTheSun_TheSuggestionTurnsTheObstructionOff()
    {
        (Level _, RoomBuilder hall) = Hall(TRVersion.Game.TR4);

        // The sun sits inside a wall column, so every ray from the room toward it is blocked.
        hall.Walls(new RectangleInt2(4, 2, 4, 2));
        hall.Room.Rebuild(relight: false);

        var sun = hall.Add(new LightInstance(LightType.Sun) { Position = Middle(4, 2, 512.0f), RotationX = -60.0f, Intensity = 0.5f });

        RoomLightReport report = RoomLightCheck.Check(RoomLightEstimate.Of(hall.Room), meantToBeDark: false);
        SunSuggestion suggestion = report.Suggestion ?? throw new AssertFailedException($"A room that the sun cannot reach is flat: depth {report.Depth}.");

        Assert.AreSame(sun, suggestion.Sun);
        Assert.IsFalse(suggestion.ObstructedByGeometry);
        Assert.AreEqual(sun.Intensity, suggestion.Intensity, "A sun that is strong already is not made weaker.");
        Assert.IsTrue(suggestion.ExpectedDepth >= LightingThresholds.Flat, $"Unblocked, the sun gives depth: {suggestion.ExpectedDepth}.");
    }

    [TestMethod]
    public void TheMapShowsTheBrightnessOfEachFloorInPercent_NorthUp_WithWallsAndOpenings()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 5, 4, slot: 0);
        RoomBuilder cellar = builder.AddRoom("Cellar", 5, 4, new VectorInt3(0, -2048, 0), slot: 1, ceiling: 2048);

        hall.Walls(new RectangleInt2(3, 2, 3, 2));
        hall.Portal(new RectangleInt2(1, 1, 1, 1), PortalDirection.Floor, cellar.Room);
        builder.Build();

        RoomLightMapView view = RoomLightMap.Render(RoomLightEstimate.Of(hall.Room));

        CollectionAssert.AreEqual(
            new[]
            {
                "z\\x   0  1  2  3  4",
                "  3   #  #  #  #  #",
                "  2   # 25 25  #  #",
                "  1   #  - 25 25  #",
                "  0   #  #  #  #  #"
            },
            view.Light.Rows.ToArray());
        CollectionAssert.AreEqual(new[] { "n", "-", "#" }, view.Light.Legend.Select(static entry => entry.Symbol).ToArray());
        Assert.IsTrue(view.Depth.Rows.Skip(1).All(static row => !row.Contains('-')), "Every sector that is no wall has a depth, an opening too.");
        Assert.IsNull(view.Cut);
    }

    [TestMethod]
    public void AMapOfALargeRoomIsCutToItsSide_AndSaysSo()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room room = builder.AddRoom("Field", RoomLightMap.MaxSide + 4, 3).Room;

        builder.Build();

        RoomLightMapView view = RoomLightMap.Render(RoomLightEstimate.Of(room));

        Assert.AreEqual(new RectangleInt2(0, 0, RoomLightMap.MaxSide - 1, 2), view.Area);
        StringAssert.Contains(view.Cut, "Ask for another area");
        Assert.AreEqual(RoomLightMap.MaxSide, view.Light.Rows[0].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length - 1);
    }

    // A hall of 8 by 6 sectors with a flat floor, walls around its border and the ambient light of a new room (0.25).
    private static (Level Level, RoomBuilder Hall) Hall(TRVersion.Game version)
    {
        var builder = new LevelBuilder(version);
        RoomBuilder hall = builder.AddRoom("Hall", 8, 6, slot: 0);

        return (builder.Build(), hall);
    }

    private static Vector3 Middle(int x, int z, float height)
        => new((x + 0.5f) * Level.SectorSizeUnit, height, (z + 0.5f) * Level.SectorSizeUnit);

    private static float Brightness(RoomLightEstimate estimate, int x, int z)
        => estimate.At(x, z)?.Brightness ?? throw new AssertFailedException($"Sector ({x}, {z}) has a floor.");
}
