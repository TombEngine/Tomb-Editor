using System.Globalization;
using System.Numerics;
using TestSupport;
using TombEditor.Controls.Panel3D;
using TombEditor.Pathfinding;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Services;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>What the label of a selected enemy says about the floor that it can get to.</summary>
[TestClass]
public sealed class EnemyReachTextTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly EnemyLimits s_walker = new() { Habitat = EnemyHabitat.Land, Zone = EnemyZone.Basic, StepUp = Click, Drop = Click };

    private readonly EnemyReachText _text = new(new LocalizationService(AppLocalization.CreateEnglish()));

    [TestInitialize]
    public void UseInvariantNumbers()
        => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    [TestMethod]
    public void EveryPictureWithoutFloorSaysWhy()
    {
        (_, MoveableInstance enemy) = CreateLevel();
        HashSet<string> texts = [];

        foreach (EnemyReachState state in Enum.GetValues<EnemyReachState>().Except([EnemyReachState.Off, EnemyReachState.NoEnemy, EnemyReachState.Shown]))
        {
            string text = _text.Describe(new EnemyReachPicture { State = state, Enemy = enemy, GameVersion = TRVersion.Game.TR4 }, enemy)!;

            Assert.IsFalse(text.Contains('\n') || text.Contains('{'), text);
            Assert.IsTrue(texts.Add(text), state + " has a text of its own.");
        }
    }

    [TestMethod]
    public void AShownFloorSaysHowMuchItIsAndHowTheEnemyMoves()
    {
        (Level level, MoveableInstance enemy) = CreateLevel();
        EnemyReachPicture picture = CreatePicture(level, enemy, new EnemyMovement(s_walker));

        // The part before the wall has 2 by 8 sectors, the gap one, and the part behind it 5 by 8.
        CollectionAssert.AreEqual(new[]
        {
            "Can get to the marked floor (sectors: 57, rooms: 1).",
            "Steps up 1 and down 1 (in clicks).",
            "Striped: sectors with the Box flag, blocked until a door or another object opens them."
        }, Lines(picture));

        // The gray floor says it, and the lines stay where they are with each edit.
        CollectionAssert.AreEqual(Lines(picture), Lines(picture with { IsOutdated = true }));
        StringAssert.EndsWith(Lines(picture with { IsFlipped = true })[0], ", with the flip maps on.");
        StringAssert.Contains(Lines(picture with { GameVersion = TRVersion.Game.TR2 })[2], "open until a door");
        StringAssert.Contains(Lines(picture with { MissesLinks = true })[3], "some ways are missing");
    }

    [TestMethod]
    public void TheMovementIsSaidAsTheFloorShowsIt()
    {
        (Level level, MoveableInstance enemy) = CreateLevel();

        Assert.AreEqual("Steps up 2 and down 4 (in clicks), jumps over gaps, uses monkey swings.",
            Movement(s_walker with { Zone = EnemyZone.Human, StepUp = 2 * Click, Drop = 100 * Click, Jumps = true, UsesMonkeySwings = true })[0]);
        Assert.AreEqual("Steps up 0.5 and down 1 (in clicks).", Movement(s_walker with { StepUp = Click / 2, Drop = 2 * Click })[0], "The zone holds it to one click.");
        Assert.AreEqual("Steps up 1 and down 1 on land (in clicks).",
            Movement(s_walker with { StepUp = 100 * Click, Drop = 100 * Click, Zone = EnemyZone.Crocodile, Habitat = EnemyHabitat.LandAndWater })[0]);
        Assert.AreEqual("Steps up 1 and down 1 on land (in clicks).", Movement(s_walker with { Habitat = EnemyHabitat.LandAndWater, InWater = s_walker })[0]);
        Assert.AreEqual("Swims, but stands on dry land.", Movement(s_walker with { Habitat = EnemyHabitat.Water })[0]);
        StringAssert.StartsWith(Movement(s_walker with { Habitat = EnemyHabitat.Air })[0], "Flies");
        Assert.AreEqual("Never enters a sector with the Box flag.", Movement(s_walker with { AvoidsBoxFlag = true })[1]);
        StringAssert.StartsWith(Movement(s_walker with { AvoidsBoxFlag = true })[2], "Striped", "It can stand on one.");
        StringAssert.Contains(Movement(s_walker, varies: true)[2], "with its OCB it can move differently");

        // Flooded rooms are only spoken of when the floor has one.
        Assert.IsFalse(Movement(s_walker with { Habitat = EnemyHabitat.Air })[1].Contains("Flooded rooms"));
        enemy.Room.Properties.Type = RoomType.Water;
        StringAssert.StartsWith(Movement(s_walker with { Habitat = EnemyHabitat.Air })[1], "Flooded rooms");
        Assert.AreEqual("Swims and stays in the water.", Movement(s_walker with { Habitat = EnemyHabitat.Water })[0]);
        Assert.AreEqual("Steps up 1 and down 1 on land (in clicks).", Movement(s_walker with { Habitat = EnemyHabitat.LandAndWater })[0]);

        string[] Movement(EnemyLimits limits, bool varies = false)
            => Lines(CreatePicture(level, enemy, new EnemyMovement(limits) { Varies = varies }, s_walker))[1..];
    }

    // A shark in a hall beside a pool, over it, and on the solid half of a sector at its edge; and a soldier on that half, whose box is as low as the pool, so its steps do not take it away.
    [TestMethod]
    [DataRow(93u, 2.5f, "Swims, but a part of the marked floor is dry land.")]
    [DataRow(93u, 4.5f, "Swims and stays in the water.")]
    [DataRow(93u, 3.2f, "Swims and stays in the water.")]
    [DataRow(95u, 3.2f, null)]
    public void AnEnemyAtAPoolIsDescribedByWhatIsMarked(uint slot, float place, string? expected)
    {
        CatalogSetup.EnsureLoaded();

        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10, new VectorInt3(0, 20 * Click, 0));
        RoomBuilder pool = builder.AddRoom("Pool", 6, 6, new VectorInt3(2, 18 * Click, 2), ceiling: 2 * Click);
        pool.Room.Properties.Type = RoomType.Water;
        hall.Portal(new RectangleInt2(3, 3, 6, 6), PortalDirection.Floor, pool.Room);
        hall.FloorCorners(3, 3, 0, 0, 0, Click);

        Level level = builder.Build();
        MoveableInstance enemy = Moveable(slot, 0, 0);
        enemy.Position = new Vector3(place, 0.0f, place) * Level.SectorSizeUnit;
        hall.Room.AddObject(level, enemy);

        string[] lines = Lines(CreatePicture(level, enemy, EngineSpec.OfOrUnknown(TRVersion.Game.TR4).Enemies.Movements[slot]));

        if (expected is not null)
            Assert.AreEqual(expected, lines[1]);
        else
            Assert.AreEqual("Gets nowhere from here. Its sector is open to the room below, and the pathfinding takes it for the floor down there.", lines.Single());
    }

    // The zones of TR4 only join the pool to the land when the land has the lower room number, and the text says what the marked floor shows.
    [TestMethod]
    [DataRow(false, true, "Goes on land and in water, steps up 1 and down 1 on land (in clicks).")]
    [DataRow(true, true, "Steps up 1 and down 1 on land (in clicks).")]
    [DataRow(false, false, "Goes on land and in water, steps up 1 and down 1 on land (in clicks).")]
    [DataRow(true, false, "Steps up 1 and down 1 on land (in clicks).")]
    public void TheCrocodileGoesInWaterOnlyWhenTheFloorShowsIt(bool isPoolFirst, bool isOnLand, string expected)
    {
        CatalogSetup.EnsureLoaded();

        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10, slot: isPoolFirst ? 1 : 0);
        RoomBuilder pool = builder.AddRoom("Pool", 6, 6, new VectorInt3(2, -Click, 2), slot: isPoolFirst ? 0 : 1, ceiling: Click);
        pool.Room.Properties.Type = RoomType.Water;
        hall.Portal(new RectangleInt2(3, 3, 6, 6), PortalDirection.Floor, pool.Room);

        Level level = builder.Build();
        MoveableInstance crocodile = Moveable(51, 1, 1);
        (isOnLand ? hall : pool).Room.AddObject(level, crocodile);

        EnemyReachPicture picture = CreatePicture(level, crocodile, EngineSpec.OfOrUnknown(TRVersion.Game.TR4).Enemies.Movements[51]);
        Assert.AreEqual(expected, Lines(picture)[1]);
    }

    // The level has the floor of one enemy, and of one that avoids the Box flag; the text only takes the way of moving from each other one.
    [TestMethod]
    public void EveryKnownEnemyHasAShortText()
    {
        (Level level, MoveableInstance enemy) = CreateLevel();
        EnemyReachPicture picture = CreatePicture(level, enemy, new EnemyMovement(s_walker));
        EnemyReachPicture withoutBoxSectors = CreatePicture(level, enemy, new EnemyMovement(s_walker with { AvoidsBoxFlag = true }));

        foreach (EnemyMovement movement in TRVersion.AllVersions.SelectMany(static version => EngineSpec.OfOrUnknown(version).Enemies.Movements.Values))
        {
            if (movement.Limits is not { } limits)
                continue;

            string[] lines = Lines((limits.AvoidsBoxFlag ? withoutBoxSectors : picture) with { Movement = movement });

            Assert.IsTrue(lines.Length <= (movement.Varies ? 4 : 3), string.Join('\n', lines));
            Assert.IsTrue(lines[1..].All(static line => line.Length <= 90), string.Join('\n', lines));

            if (limits.Habitat is EnemyHabitat.Land or EnemyHabitat.LandAndWater)
            {
                EnemySteps steps = EnemySteps.Of(limits);

                StringAssert.Contains(lines[1].ToLowerInvariant(), $"steps up {steps.Up / Click} and down {steps.Down / Click} ");
                Assert.IsFalse(lines[1].Contains("in water"), "The marked floor has none.");
            }
        }
    }

    [TestMethod]
    public void OnlyTheSelectedEnemyIsDescribed()
    {
        (Level level, MoveableInstance enemy) = CreateLevel();
        EnemyReachPicture picture = CreatePicture(level, enemy, new EnemyMovement(s_walker));
        MoveableInstance other = Moveable(95, 6, 2);

        enemy.Room.AddObject(level, other);

        Assert.IsNotNull(_text.Describe(picture, enemy));
        Assert.IsNull(_text.Describe(picture, other));
        Assert.IsNull(_text.Describe(picture, null));
        Assert.IsNull(_text.Describe(EnemyReachPicture.Off, enemy), "The switch is off.");
        Assert.IsNull(_text.Describe(new EnemyReachPicture { State = EnemyReachState.NoEnemy }, null), "Nothing asks for an enemy.");
    }

    private string[] Lines(EnemyReachPicture picture)
        => _text.Describe(picture, picture.Enemy)!.Split('\n');

    private static MoveableInstance Moveable(uint slot, int x, int z)
        => new() { WadObjectId = new WadMoveableId(slot), Position = new Vector3((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit) };

    // A hall with a wall of a high step, and a gap with the Box flag in it.
    private static (Level Level, MoveableInstance Enemy) CreateLevel()
    {
        CatalogSetup.EnsureLoaded();

        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10, ceiling: 6 * Click);

        hall.Floor(new RectangleInt2(3, 1, 3, 8), 4 * Click).Floor(new RectangleInt2(3, 4, 3, 4), 0).Flags(new RectangleInt2(3, 4, 3, 4), SectorFlags.Box);

        Level level = builder.Build();
        MoveableInstance enemy = Moveable(95, 1, 1);

        hall.Room.AddObject(level, enemy);
        return (level, enemy);
    }

    private static EnemyReachPicture CreatePicture(Level level, MoveableInstance enemy, EnemyMovement movement, EnemyLimits? searched = null)
    {
        PathfindingPreview preview = PathfindingPreview.Build(level);
        EnemyLimits limits = searched ?? movement.Limits!;
        SectorPlace start = EnemyStart.Of(enemy.Room, enemy.Position, limits, flipped: false);
        EnemyReachArea area = EnemyReach.FindAll(preview, limits, flipped: false, new EnemyPlace(start.Room, start.Sector.X, start.Sector.Y));

        return new EnemyReachPicture
        {
            State = EnemyReachState.Shown,
            Enemy = enemy,
            Movement = movement,
            GameVersion = TRVersion.Game.TR4,
            Preview = preview,
            Area = area,
            Floor = EnemyReachFloorBuilder.Build(preview, area, flipped: false)
        };
    }
}
