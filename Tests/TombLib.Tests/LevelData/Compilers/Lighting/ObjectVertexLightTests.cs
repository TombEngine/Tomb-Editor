using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.Lighting;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers.Lighting;

/// <summary>The light that a view draws on an object that is a part of its room is the one that the compiler writes: each vertex is looked up in the compiled room by its place.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public class ObjectVertexLightTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void MergedStaticMeshes_HaveTheColorsThatTheCompilerWrites(TRVersion.Game version)
        => AssertLikeCompiled(CompileLevels.Build("Effects", version), minimumObjects: 4);

    [TestMethod]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ImportedGeometry_HasTheColorsThatTheCompilerWrites(TRVersion.Game version)
        => AssertLikeCompiled(ImportedModels(version), minimumObjects: 4);

    [TestMethod]
    public void RoomLightOf32Bits_GivesTheColorsThatTheCompilerWrites()
    {
        Level level = ImportedModels(TRVersion.Game.TRNG);
        level.Settings.Room32BitLighting = true;

        AssertLikeCompiled(level, minimumObjects: 4);
    }

    [TestMethod]
    public void ObjectsThatAreNoPartOfTheRoomOrHaveOneLight_HaveNone()
    {
        Level level = CompileLevels.Build("ImportedGeometry", TRVersion.Game.TR4);

        foreach (ImportedGeometryInstance instance in level.ExistingRooms.SelectMany(room => room.Objects).OfType<ImportedGeometryInstance>().Where(instance => instance.Model.LoadedModel is not null))
            Assert.AreEqual(instance.LightingModel == ImportedGeometryLightingModel.CalculateFromLightsInRoom, LightOf(instance) is not null);

        level = CompileLevels.Build("Effects", TRVersion.Game.TR4);
        StaticInstance merged = level.ExistingRooms.SelectMany(room => room.Objects).OfType<StaticInstance>().First();

        Assert.IsNotNull(LightOf(merged));

        level.Settings.FastMode = true;
        Assert.IsNull(LightOf(merged), "A fast compile merges nothing.");

        level.Settings.FastMode = false;
        level.Settings.AutoStaticMeshMerges.Clear();
        Assert.IsNull(LightOf(merged));
    }

    [TestMethod]
    public void EachChangeThatTheLightDependsOn_IsNoticed()
    {
        Level level = ImportedModels(TRVersion.Game.TombEngine);
        Room room = level.ExistingRooms.First(room => room.Objects.OfType<ImportedGeometryInstance>().Any());
        ImportedGeometryInstance instance = room.Objects.OfType<ImportedGeometryInstance>().First();
        LightInstance light = room.Objects.OfType<LightInstance>().First();
        ObjectVertexLight before = LightOf(instance)!;

        Assert.IsTrue(before.IsSameAs(LightOf(instance)!));

        AssertNoticed("the place", () => instance.Position += new Vector3(1.0f, 0.0f, 0.0f));
        AssertNoticed("the turn", () => instance.RotationY += 10.0f);
        AssertNoticed("the size", () => instance.Scale *= 2.0f);
        AssertNoticed("the edges", () => instance.SharpEdges = !instance.SharpEdges);
        AssertNoticed("the color", () => instance.Color *= 0.5f);
        AssertNoticed("the ambient light", () => room.Properties.AmbientLight *= 0.5f);
        AssertNoticed("the place of a light", () => light.Position += new Vector3(0.0f, 1.0f, 0.0f));
        AssertNoticed("the color of a light", () => light.Color *= 0.5f);
        AssertNoticed("a light that is off", () => light.Enabled = false);
        AssertNoticed("a light that is on again", () => light.Enabled = true);
        AssertNoticed("a light that leaves imported geometry out", () => light.IsUsedForImportedGeometry = false);
        AssertNoticed("a light that throws shadows", () => light.IsObstructedByRoomGeometry = !light.IsObstructedByRoomGeometry);
        light.IsObstructedByRoomGeometry = true;
        before = LightOf(instance)!;
        AssertNoticed("the geometry of the room", () => room.Rebuild(relight: false));
        AssertNoticed("another engine", () => level.Settings.GameVersion = TRVersion.Game.TR4);

        void AssertNoticed(string what, Action change)
        {
            change();

            ObjectVertexLight after = LightOf(instance)!;

            Assert.IsFalse(before.IsSameAs(after), what);
            before = after;
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AnyPartOfTheVertices_GetsTheLightOfTheWhole(TRVersion.Game version)
    {
        ImportedGeometryInstance instance = ImportedModels(version).ExistingRooms.SelectMany(room => room.Objects).OfType<ImportedGeometryInstance>().First();
        ObjectVertexLight light = LightOf(instance)!;
        var whole = new Vector3[light.VertexCount];
        light.Calculate(0, whole);
        int count = instance.Model.LoadedModel!.Meshes.Sum(mesh => mesh.Vertices.Count);

        Assert.AreEqual(version == TRVersion.Game.TombEngine ? count : 0, light.BackStart, "Only TombEngine lights the back of a face by itself.");

        for (int start = 0; start < whole.Length; start++)
        {
            for (int length = 0; length <= whole.Length - start; length += 3)
            {
                var part = new Vector3[length];
                light.Calculate(start, part);
                CollectionAssert.AreEqual(whole[start..(start + length)], part);
            }
        }
    }

    [TestMethod]
    public void TheVerticesThatAreJoined_AreKnownFromAnEarlierLightOnlyAtTheSamePlace()
    {
        Level level = ImportedModels(TRVersion.Game.TR4);
        ImportedGeometryInstance instance = level.ExistingRooms.SelectMany(room => room.Objects).OfType<ImportedGeometryInstance>().First();
        ObjectVertexLight earlier = LightOf(instance)!;
        Calculate(earlier);

        instance.Room.Properties.AmbientLight *= 0.5f;
        AssertLikeNew();

        // So small that all corners are at one place.
        instance.Scale = 0.0001f;
        AssertLikeNew();
        Assert.AreEqual(1, Calculate(LightOf(instance)!).Distinct().Count());

        void AssertLikeNew()
        {
            ObjectVertexLight light = LightOf(instance)!;
            var joined = new Vector3[light.VertexCount];

            light.Calculate(0, joined);
            light.Join(joined, earlier);
            CollectionAssert.AreEqual(Calculate(LightOf(instance)!), joined);
        }
    }

    private static void AssertLikeCompiled(Level level, int minimumObjects)
    {
        CompiledRooms compiled = CompiledRooms.Of(level);
        int found = 0;

        foreach (Room room in level.ExistingRooms)
        {
            ILookup<Vector3, Vector3> written = level.IsTombEngine
                ? compiled.TombEngine(room).Vertices.ToLookup(vertex => vertex.Position, vertex => vertex.Color * 2.0f)
                : ClassicLight(level, compiled.Classic(room).Vertices);

            foreach (ObjectInstance instance in room.Objects)
            {
                if (LightOf(instance) is not { } light)
                    continue;

                Vector3[] places = instance is StaticInstance mesh
                    ? [.. level.Settings.WadTryGetStatic(mesh.WadObjectId).Mesh.VertexPositions]
                    : [.. ((ImportedGeometryInstance)instance).Model.LoadedModel!.Meshes.SelectMany(part => part.Vertices).Select(vertex => MathC.Round(vertex.Position))];
                Vector3[] colors = Calculate(light);
                bool isDark = true;

                for (int i = 0; i < places.Length; i++)
                {
                    Vector3 place = PlaceOf(room, (PositionBasedObjectInstance)instance, places[i], level.IsTombEngine);

                    CollectionAssert.Contains(written[place].ToArray(), colors[i], $"{room.Name}, {instance}, vertex {i}");
                    isDark &= colors[i] == Vector3.Zero;
                }

                Assert.IsFalse(isDark, $"{room.Name}, {instance}");
                found++;
            }
        }

        Assert.IsTrue(found >= minimumObjects, $"{found} objects have a light.");
    }

    private static ILookup<Vector3, Vector3> ClassicLight(Level level, List<tr_room_vertex> vertices)
    {
        ClassicShadeColorRules rules = ClassicShadeColorRules.For(level.Settings);
        return vertices.ToLookup(vertex => new Vector3(vertex.Position.X, vertex.Position.Y, vertex.Position.Z), vertex => rules.ToLight(rules.Read(vertex)));
    }

    private static Vector3 PlaceOf(Room room, PositionBasedObjectInstance instance, Vector3 position, bool isTombEngine)
    {
        float scale = instance is ImportedGeometryInstance geometry ? geometry.Scale : 1.0f;
        Matrix4x4 rotation = instance.RotationMatrix;
        Vector3 place = MathC.HomogenousTransform(position, rotation * Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(instance.Position));

        return isTombEngine
            ? new Vector3(place.X, -(place.Y + room.WorldPos.Y), place.Z)
            : new Vector3((short)place.X, (short)-(place.Y + room.WorldPos.Y), (short)place.Z);
    }

    private static Vector3[] Calculate(ObjectVertexLight light)
    {
        var colors = new Vector3[light.VertexCount];
        light.Calculate(0, colors);
        light.Join(colors, earlier: null);
        return colors;
    }

    private static ObjectVertexLight? LightOf(ObjectInstance instance) => instance switch
    {
        StaticInstance mesh when mesh.Room.Level.Settings.WadTryGetStatic(mesh.WadObjectId) is { } item => ObjectVertexLight.OfStatic(mesh, item.Mesh, new RoomLightState(mesh.Room)),
        ImportedGeometryInstance { Model.LoadedModel: { } model } geometry => ObjectVertexLight.OfImported(geometry, model, new RoomLightState(geometry.Room)),
        _ => null
    };

    private static Level ImportedModels(TRVersion.Game version)
    {
        Level level = CompileLevels.Build("ImportedGeometry", version);

        foreach (ImportedGeometryInstance instance in level.ExistingRooms.SelectMany(room => room.Objects).OfType<ImportedGeometryInstance>())
            instance.LightingModel = ImportedGeometryLightingModel.CalculateFromLightsInRoom;

        return level;
    }
}
