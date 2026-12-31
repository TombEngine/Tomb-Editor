using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Develop;

/// <summary>
/// An ordinary level of nine halls: doors between them, blocks, ramps, slopes, diagonal steps and walls, pools below, a loft above, a flip room, lights, objects and triggers. The details come from
/// random numbers that are the same on every machine.
/// </summary>
internal static class ManyRoomsLevel
{
    private const int Click = Level.FullClickHeight;
    private const int RoomsPerSide = 3;
    private const int Step = 8;

    /// <summary>Puts the rooms into a level.</summary>
    public static void Build(LevelBuilder builder)
    {
        var random = new Random(100);
        var halls = new RoomBuilder[RoomsPerSide, RoomsPerSide];

        for (int x = 0; x < RoomsPerSide; x++)
        {
            for (int z = 0; z < RoomsPerSide; z++)
                halls[x, z] = Hall(builder, random, x, z);
        }

        for (int x = 0; x < RoomsPerSide; x++)
        {
            for (int z = 0; z < RoomsPerSide; z++)
            {
                int start = 3 + random.Next(3);

                if (x + 1 < RoomsPerSide)
                    halls[x, z].Portal(new RectangleInt2(Step + 1, start, Step + 1, start + 1), PortalDirection.WallPositiveX, halls[x + 1, z].Room);

                PortalOpacity opacity = (x + z) % 2 == 0 ? PortalOpacity.TraversableFaces : PortalOpacity.None;

                if (z + 1 < RoomsPerSide && x != 1)
                    halls[x, z].Portal(new RectangleInt2(start, Step + 1, start + 1, Step + 1), PortalDirection.WallPositiveZ, halls[x, z + 1].Room, opacity);
            }
        }

        Pool(builder, halls[0, 0], PortalOpacity.None);
        Pool(builder, halls[2, 1], PortalOpacity.TraversableFaces);
        Loft(builder, halls[1, 1]);

        foreach (RoomBuilder hall in halls)
            Fill(hall, random);

        halls[0, 0].Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = At(5, 5, 0) });
        CameraInstance camera = halls[1, 0].Add(new CameraInstance { Position = At(4, 4, 4) });

        halls[1, 0].Add(new TriggerInstance(new RectangleInt2(6, 6, 6, 6))
        {
            TriggerType = TriggerType.Trigger,
            TargetType = TriggerTargetType.Camera,
            Target = camera,
            Timer = new TriggerParameterUshort(3)
        });

        builder.AddFlipRoom(halls[2, 2].Room, 1).Floor(new RectangleInt2(4, 4, 6, 4), 2 * Click).Room.Properties.AmbientLight = new Vector3(0.7f, 0.2f, 0.2f);

        halls[1, 2].Add(new TriggerInstance(new RectangleInt2(6, 6, 6, 6))
        {
            TriggerType = TriggerType.Trigger,
            TargetType = TriggerTargetType.FlipMap,
            Target = new TriggerParameterUshort(1),
            Timer = new TriggerParameterUshort(0)
        });
    }

    private static RoomBuilder Hall(LevelBuilder builder, Random random, int x, int z)
    {
        const int far = Step;
        int height = (12 + 2 * random.Next(4)) * Click;
        RoomBuilder hall = builder.AddRoom($"Hall {x} {z}", Step + 2, Step + 2, new VectorInt3(x * Step, (random.Next(3) - 1) * Click, z * Step), ceiling: height);

        hall.Room.Properties.AmbientLight = new Vector3(0.2f + 0.1f * random.Next(5), 0.2f + 0.1f * random.Next(5), 0.2f + 0.1f * random.Next(5));

        hall.Floor(new RectangleInt2(1, 1, 2, 3), Height());
        hall.FloorSlope(new RectangleInt2(4, 1, 5, 2), (Direction)(1 + random.Next(4)), Click + Height());
        hall.FloorCorners(7, 2, Height(), Height(), Height(), Height());
        hall.FloorCorners(2, 6, Height(), Height(), Height(), Height(), splitToggled: true);

        // A diagonal step whose corner in the back stays on the floor.
        int top = 2 * Click + Height();
        hall.FloorCorners(5, 7, top, top, 0, top, DiagonalSplit.XnZp);

        hall.CeilingSlope(new RectangleInt2(1, 1, 7, 1), Direction.PositiveZ, Click, height - 2 * Click);
        hall.CeilingCorners(6, 6, height, height - Click, height - Click, height);
        hall.Walls(new RectangleInt2(far, far, far, far));
        hall.DiagonalWall(1, far, DiagonalSplit.XnZp);
        hall.DiagonalWall(far, 1, DiagonalSplit.XpZn);
        hall.Flags(new RectangleInt2(3, 5, 3, 5), SectorFlags.DeathFire);
        hall.Flags(new RectangleInt2(4, 5, 4, 5), SectorFlags.Monkey | SectorFlags.ClimbPositiveX);
        hall.Flags(new RectangleInt2(6, 3, 6, 3), SectorFlags.Box);
        return hall;

        int Height()
            => random.Next(3) * Click;
    }

    private static void Pool(LevelBuilder builder, RoomBuilder hall, PortalOpacity opacity)
    {
        const int depth = 8 * Click;
        VectorInt3 position = hall.Room.Position;
        RoomBuilder pool = builder.AddRoom("Pool of " + hall.Room.Name, 6, 6, new VectorInt3(position.X + 2, position.Y - depth, position.Z + 2), ceiling: depth);

        pool.Room.Properties.Type = RoomType.Water;
        pool.Room.Properties.LightEffectStrength = 1;
        pool.Room.Properties.AmbientLight = new Vector3(0.1f, 0.3f, 0.5f);
        pool.FloorSlope(new RectangleInt2(1, 1, 4, 1), Direction.PositiveX, Click);
        pool.Add(new LightInstance(LightType.Point) { Position = At(2, 2, 3), Color = new Vector3(0.2f, 0.9f, 0.9f), Intensity = 0.6f, OuterRange = 3.0f });

        hall.Floor(new RectangleInt2(3, 3, 4, 4), 0);
        hall.Portal(new RectangleInt2(3, 3, 4, 4), PortalDirection.Floor, pool.Room, opacity);
    }

    private static void Loft(LevelBuilder builder, RoomBuilder hall)
    {
        VectorInt3 position = hall.Room.Position;
        int height = hall.Room.Sectors[4, 4].Ceiling.Max;
        RoomBuilder loft = builder.AddRoom("Loft", 6, 6, new VectorInt3(position.X + 2, position.Y + height, position.Z + 2), ceiling: 8 * Click);

        hall.Portal(new RectangleInt2(3, 3, 4, 3), PortalDirection.Ceiling, loft.Room);
        loft.Add(new LightInstance(LightType.Sun) { Position = At(2, 2, 3), RotationX = 45.0f, RotationY = 30.0f, Intensity = 0.4f });
    }

    private static void Fill(RoomBuilder hall, Random random)
    {
        LightType[] kinds = [LightType.Point, LightType.Shadow, LightType.Spot];

        for (int i = 0; i < 2; i++)
        {
            hall.Add(new LightInstance(kinds[random.Next(kinds.Length)])
            {
                Position = At(1 + random.Next(Step), 1 + random.Next(Step), 2 + random.Next(6)),
                Color = new Vector3(0.5f + random.Next(6) / 10.0f, 0.6f, 0.4f + random.Next(4) / 10.0f),
                Intensity = 0.2f + random.Next(8) / 10.0f,
                InnerRange = 1.0f,
                OuterRange = 3.0f + random.Next(5),
                RotationX = random.Next(8) * 45.0f,
                RotationY = random.Next(8) * 45.0f
            });
        }

        MoveableInstance item = hall.Add(new MoveableInstance
        {
            WadObjectId = new WadMoveableId(CompileLevels.SecondMoveableId),
            Position = At(5, 5, 0),
            RotationY = random.Next(8) * 45.0f,
            CodeBits = (byte)(random.Next(2) * 31),
            Ocb = (short)random.Next(4)
        });

        hall.Add(new StaticInstance { WadObjectId = new WadStaticId((uint)random.Next(2)), Position = At(6, 5, 0), RotationY = random.Next(8) * 45.0f });

        hall.Add(new TriggerInstance(new RectangleInt2(3, 6, 4, 7))
        {
            TriggerType = (TriggerType)random.Next(6),
            TargetType = TriggerTargetType.Object,
            Target = item,
            Timer = new TriggerParameterUshort((ushort)random.Next(6)),
            OneShot = random.Next(2) == 0
        });
    }

    private static Vector3 At(int x, int z, int clicks)
        => new((x + 0.5f) * Level.SectorSizeUnit, clicks * Click, (z + 0.5f) * Level.SectorSizeUnit);
}
