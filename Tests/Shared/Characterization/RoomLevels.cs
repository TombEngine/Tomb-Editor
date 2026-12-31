using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;

namespace TestSupport;

/// <summary>
/// Shapes of levels for the golden tests of the compiled rooms, beside the ones of <see cref="CompileLevels"/>: light effects and merged static meshes, lights, and rooms and portals at the
/// edges of what the engines take. The rooms of a shape that do not belong together stand apart, so a change of one of them shows by its name.
/// </summary>
internal static class RoomLevels
{
    private const int Click = Level.FullClickHeight;

    private const uint EffectStaticId = 20;
    private const uint ShadeStaticId = 21;
    private const uint TintStaticId = 22;
    private const uint ClearStaticId = 23;
    private const uint MissingStaticId = 24;

    /// <summary>
    /// Rooms that glow, shimmer or move with different strengths; a misty hall and a reflecting hall over water, the second one with a lower square beside the pool; a room that moves and has
    /// static meshes merged into it, some of which glow or move by themselves; and a room beside one with a horizon.
    /// </summary>
    public static void Effects(LevelBuilder builder)
    {
        (RoomLightEffect Effect, byte Strength)[] effects =
            [(RoomLightEffect.Glow, 1), (RoomLightEffect.Glow, 4), (RoomLightEffect.Mist, 4), (RoomLightEffect.Movement, 3), (RoomLightEffect.GlowAndMovement, 4)];

        for (int i = 0; i < effects.Length; i++)
        {
            RoomBuilder room = builder.AddRoom(effects[i].Effect + " " + effects[i].Strength, 4, 4, new VectorInt3(i * 6, 0, 0));
            room.Room.Properties.LightEffect = effects[i].Effect;
            room.Room.Properties.LightEffectStrength = effects[i].Strength;
        }

        HallOverWater(builder, "Mist", RoomLightEffect.Mist, hallStrength: 1, waterStrength: 0, new VectorInt3(0, 0, 8));
        HallOverWater(builder, "Reflection", RoomLightEffect.Reflection, hallStrength: 1, waterStrength: 2, new VectorInt3(10, 0, 8)).Floor(new RectangleInt2(6, 6, 6, 6), -Click);

        MergedStatics(builder, new VectorInt3(20, 0, 8));

        RoomBuilder open = builder.AddRoom("Open", 6, 6, new VectorInt3(0, 0, 20));
        RoomBuilder beside = builder.AddRoom("Beside", 6, 6, new VectorInt3(4, 0, 20));
        RoomBuilder away = builder.AddRoom("Away", 6, 6, new VectorInt3(8, 0, 20));

        open.Room.Properties.FlagHorizon = true;
        open.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, beside.Room);
        beside.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, away.Room);
    }

    /// <summary>
    /// Two dark and two bright rooms that share one corner, each pair joined by a portal; a room with lights from weak to stronger than the engines count, with lights that are off, black or
    /// only for the baked light, and with the kinds of light that not every engine has; and a hidden room with a light.
    /// </summary>
    public static void Lights(LevelBuilder builder)
    {
        RoomBuilder[] corners = new RoomBuilder[4];

        for (int i = 0; i < corners.Length; i++)
        {
            bool isBright = i >= 2;

            corners[i] = builder.AddRoom((isBright ? "Bright " : "Dark ") + i % 2, 6, 6, new VectorInt3(i % 2 * 4, 0, isBright ? 4 : 0));
            corners[i].Room.Properties.AmbientLight = new Vector3((isBright ? 0.8f : 0.1f) + i % 2 * 0.1f);
        }

        corners[0].Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, corners[1].Room);
        corners[2].Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, corners[3].Room);

        RoomBuilder strong = builder.AddRoom("Strong", 6, 6, new VectorInt3(14, 0, 0));
        float[] intensities = [0.5f, 3.0f, 4.5f, 9.0f, -5.0f, 0.0f];

        for (int i = 0; i < intensities.Length; i++)
            strong.Add(new LightInstance(LightType.Point) { Position = At(1 + i % 4, 1 + i / 4), Color = new Vector3(1.0f, 0.75f, 0.5f), Intensity = intensities[i], OuterRange = 2.0f });

        strong.Add(new LightInstance(LightType.Shadow) { Position = At(3, 3), Intensity = 6.0f, OuterRange = 2.0f });
        strong.Add(new LightInstance(LightType.FogBulb) { Position = At(4, 3), Intensity = 0.5f, OuterRange = 3.0f });
        strong.Add(new LightInstance(LightType.Effect) { Position = At(1, 4) });
        strong.Add(new LightInstance(LightType.Point) { Position = At(2, 4), Color = Vector3.Zero });
        strong.Add(new LightInstance(LightType.Point) { Position = At(3, 4), Enabled = false });
        strong.Add(new LightInstance(LightType.Point) { Position = At(4, 4), IsDynamicallyUsed = false });

        RoomBuilder hidden = builder.AddRoom("Hidden", 4, 4, new VectorInt3(14, 0, 8));
        hidden.Room.Properties.Hidden = true;
        hidden.Add(new LightInstance(LightType.Point) { Position = At(1, 1), Color = new Vector3(1.0f, 0.0f, 0.0f), OuterRange = 2.0f });
    }

    /// <summary>
    /// Walls under, in and beside a ceiling portal, above which the room goes on, stands a wall or opens to a side; rooms joined by two portals through one wall; quicksand, rain and snow; a room
    /// so high that its sectors have no height in the classic engines; one with slopes that are too steep for them; one that is longer than they take; one that is
    /// partly outside of the map; and one with triggers that only some engines know.
    /// </summary>
    public static void Edges(LevelBuilder builder)
    {
        const int High = 12 * Click;
        RoomBuilder low = builder.AddRoom("Low", 10, 8, ceiling: High);
        RoomBuilder upper = builder.AddRoom("Upper", 8, 8, new VectorInt3(0, High, 0));
        RoomBuilder side = builder.AddRoom("Side", 5, 8, new VectorInt3(6, High, 0));
        RoomBuilder balcony = builder.AddRoom("Balcony", 8, 5, new VectorInt3(0, High, 6));

        low.Walls(new RectangleInt2(3, 3, 3, 4));
        low.Walls(new RectangleInt2(6, 2, 6, 2));
        low.DiagonalWall(1, 5, DiagonalSplit.XnZp);
        upper.Walls(new RectangleInt2(3, 4, 3, 4));
        low.Portal(new RectangleInt2(1, 1, 5, 6), PortalDirection.Ceiling, upper.Room);
        upper.Portal(new RectangleInt2(7, 1, 7, 5), PortalDirection.WallPositiveX, side.Room);
        upper.Portal(new RectangleInt2(2, 7, 4, 7), PortalDirection.WallPositiveZ, balcony.Room);

        SectorFlags[] climbs = [SectorFlags.ClimbPositiveZ, SectorFlags.ClimbNegativeZ, SectorFlags.ClimbPositiveX, SectorFlags.ClimbNegativeX, SectorFlags.ClimbAny];

        for (int i = 0; i < climbs.Length; i++)
            low.Flags(new RectangleInt2(i + 1, 1, i + 1, 1), climbs[i]);

        RoomBuilder center = builder.AddRoom("Center", 8, 8, new VectorInt3(20, 0, 0));
        RoomBuilder right = builder.AddRoom("Right", 5, 8, new VectorInt3(26, 0, 0));
        RoomBuilder behind = builder.AddRoom("Behind", 8, 5, new VectorInt3(20, 0, 6), ceiling: High);

        center.Portal(new RectangleInt2(7, 1, 7, 2), PortalDirection.WallPositiveX, right.Room);
        center.Portal(new RectangleInt2(7, 4, 7, 5), PortalDirection.WallPositiveX, right.Room);
        center.Portal(new RectangleInt2(1, 7, 2, 7), PortalDirection.WallPositiveZ, behind.Room);
        center.Portal(new RectangleInt2(5, 7, 6, 7), PortalDirection.WallPositiveZ, behind.Room, PortalOpacity.TraversableFaces);

        RoomType[] types = [RoomType.Quicksand, RoomType.Rain, RoomType.Snow];

        for (int i = 0; i < types.Length; i++)
        {
            RoomBuilder room = builder.AddRoom(types[i].ToString(), 4, 4, new VectorInt3(i * 6, 0, 12));
            room.Room.Properties.Type = types[i];
            room.Room.Properties.TypeStrength = 1;
        }

        builder.AddRoom("Skyscraper", 4, 4, new VectorInt3(20, 124 * Click, 14)).Floor(new RectangleInt2(1, 1, 1, 1), 8 * Click);

        const int steep = 130 * Click;
        builder.AddRoom("Steep", 6, 4, new VectorInt3(28, 0, 14), ceiling: steep + 8 * Click)
            .FloorCorners(1, 1, 20 * Click, 0, 0, 0)
            .FloorCorners(2, 1, 20 * Click, 10 * Click, 0, 0)
            .FloorSlope(new RectangleInt2(3, 2, 3, 2), Direction.PositiveX, steep);

        builder.AddRoom("Long", 34, 3, new VectorInt3(0, 0, 20));
        builder.AddRoom("Outside", 4, 4, new VectorInt3(-2, 0, 26));
        RareTriggers(builder, new VectorInt3(8, 0, 26));
    }

    // A camera that looks at an item, trigger kinds that not every engine has, and in Tomb Engine the event sets.
    private static void RareTriggers(LevelBuilder builder, VectorInt3 position)
    {
        RoomBuilder room = builder.AddRoom("Triggers", 8, 4, position);
        MoveableInstance item = room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(CompileLevels.SecondMoveableId), Position = At(6, 2) });
        var triggers = new List<(TriggerType Type, TriggerTargetType TargetType, ITriggerParameter Target)>
        {
            (TriggerType.Trigger, TriggerTargetType.Target, item),
            (TriggerType.Skeleton, TriggerTargetType.Object, item),
            (TriggerType.ConditionNg, TriggerTargetType.Object, item)
        };

        if (builder.Level.IsTombEngine)
        {
            var volumes = new VolumeEventSet { Name = "Volumes" };
            var globals = new GlobalEventSet { Name = "Globals" };
            builder.Level.Settings.VolumeEventSets.Add(volumes);
            builder.Level.Settings.GlobalEventSets.Add(globals);
            triggers.Add((TriggerType.Trigger, TriggerTargetType.VolumeEvent, new TriggerParameterString(volumes.Name)));
            triggers.Add((TriggerType.Trigger, TriggerTargetType.GlobalEvent, new TriggerParameterString(globals.Name)));
        }

        for (int i = 0; i < triggers.Count; i++)
        {
            room.Add(new TriggerInstance(new RectangleInt2(i + 1, 1, i + 1, 1))
            {
                TriggerType = triggers[i].Type,
                TargetType = triggers[i].TargetType,
                Target = triggers[i].Target,
                Timer = new TriggerParameterUshort(1),
                OneShot = i % 2 == 0
            });
        }
    }

    private static RoomBuilder HallOverWater(LevelBuilder builder, string name, RoomLightEffect effect, byte hallStrength, byte waterStrength, VectorInt3 position)
    {
        RoomBuilder hall = builder.AddRoom(name + " hall", 8, 8, position);
        RoomBuilder pool = builder.AddRoom(name + " pool", 6, 6, position + new VectorInt3(1, -4 * Click, 1), ceiling: 4 * Click);

        hall.Room.Properties.LightEffect = effect;
        hall.Room.Properties.LightEffectStrength = hallStrength;
        pool.Room.Properties.Type = RoomType.Water;
        pool.Room.Properties.LightEffectStrength = waterStrength;
        hall.Portal(new RectangleInt2(2, 2, 4, 4), PortalDirection.Floor, pool.Room, PortalOpacity.TraversableFaces);
        return hall;
    }

    // The static meshes are in a wad of their own, so that the wad of the other levels stays as it is.
    private static void MergedStatics(LevelBuilder builder, VectorInt3 position)
    {
        LevelSettings settings = builder.Level.Settings;
        RoomBuilder room = builder.AddRoom("Statics", 7, 5, position);
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        foreach (uint id in new[] { EffectStaticId, ShadeStaticId, TintStaticId, ClearStaticId })
            wad.Statics.Add(new WadStaticId(id), WadFixture.Static(id, WadFixture.CheckerTexture(32, 32), WadMeshLightingType.VertexColors));

        // Each vertex glows, moves, does both or none of it. The last polygon has one or two corners only.
        WadMesh mesh = wad.Statics[new WadStaticId(EffectStaticId)].Mesh;

        for (int i = 0; i < mesh.VertexPositions.Count; i++)
            mesh.VertexAttributes.Add(new VertexAttributes { Glow = i % 2 * 32, Move = i / 2 % 2 * 16 });

        WadPolygon thin = mesh.Polys[1];
        thin.Index2 = thin.Index1;
        thin.Index3 = thin.Index1;
        mesh.Polys.Add(thin);

        // Black, half bright and white: what the shades mean when they are read as effects.
        WadMesh shaded = wad.Statics[new WadStaticId(ShadeStaticId)].Mesh;

        for (int i = 0; i < shaded.VertexColors.Count; i++)
            shaded.VertexColors[i] = new Vector3(i % 3 * 0.375f + 0.25f);

        settings.Wads.Add(InMemoryWad.Create(wad));
        settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(EffectStaticId, true, false, false, false, settings));
        settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(ShadeStaticId, true, true, false, false, settings));
        settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(TintStaticId, true, false, true, false, settings));
        settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(ClearStaticId, true, false, false, true, settings));
        settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(MissingStaticId, true, false, false, false, settings));

        room.Room.Properties.LightEffect = RoomLightEffect.Movement;
        room.Room.Properties.LightEffectStrength = 2;
        room.Add(new LightInstance(LightType.Point) { Position = At(3, 2), Color = new Vector3(1.0f, 0.8f, 0.6f), Intensity = 0.8f, OuterRange = 3.0f });

        for (uint id = EffectStaticId; id <= MissingStaticId; id++)
        {
            float turn = (id - EffectStaticId) * 90.0f;
            room.Add(new StaticInstance { WadObjectId = new WadStaticId(id), Position = At((int)(id - EffectStaticId) + 1, 1), RotationY = turn, Color = new Vector3(0.9f, 0.8f, 0.7f) });
        }
    }

    private static Vector3 At(int x, int z)
        => new((x + 0.5f) * Level.SectorSizeUnit, Click, (z + 0.5f) * Level.SectorSizeUnit);
}
