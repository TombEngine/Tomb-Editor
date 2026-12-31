using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Characterization.EngineAnswers;

/// <summary>What the engine questions put into the fixture level: objects that it does not have in every engine, and small wads.</summary>
internal static class EngineLevels
{
    /// <summary>Adds an object to the hall of the open level and selects it, without the checks of the editor.</summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <param name="bench">The bench with the level.</param>
    /// <param name="instance">The object.</param>
    /// <returns>The object.</returns>
    public static T Place<T>(this EngineBench bench, T instance)
        where T : PositionBasedObjectInstance
    {
        instance.Position = bench.Handles.Hall.GetFloorMidpointPosition(6, 6);
        bench.Handles.Hall.AddObject(bench.Level, instance);
        bench.Workspace.Selection.SelectObject(instance);

        return instance;
    }

    /// <summary>Makes a mesh of one triangle.</summary>
    /// <param name="lighting">Whether the mesh takes light or has baked vertex colors.</param>
    /// <returns>The mesh.</returns>
    public static WadMesh Mesh(WadMeshLightingType lighting)
        => new() { Name = "Mesh", LightingType = lighting };

    /// <summary>Adds a wad with one moveable of one mesh to the settings of a level.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="slot">The slot of the moveable.</param>
    /// <param name="lighting">The light of its mesh.</param>
    public static void AddMoveable(this LevelSettings settings, uint slot, WadMeshLightingType lighting = WadMeshLightingType.Normals)
    {
        var wad = new Wad2 { GameVersion = settings.GameVersion.Native() };
        var moveable = new WadMoveable(new WadMoveableId(slot));

        moveable.Bones.Add(new WadBone { Name = "Root", Mesh = Mesh(lighting) });
        wad.Moveables.Add(moveable.Id, moveable);
        settings.Wads.Add(InMemoryWad.Create(wad));
    }

    /// <summary>Adds a wad with one static mesh to the settings of a level.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="slot">The slot of the static mesh.</param>
    /// <param name="lighting">The light of its mesh.</param>
    /// <param name="shatter">Whether the wad says that it shatters.</param>
    public static void AddStatic(this LevelSettings settings, uint slot, WadMeshLightingType lighting = WadMeshLightingType.Normals, bool shatter = false)
    {
        var wad = new Wad2 { GameVersion = settings.GameVersion.Native() };
        var wadStatic = new WadStatic(new WadStaticId(slot)) { Mesh = Mesh(lighting), Shatter = shatter };

        wad.Statics.Add(wadStatic.Id, wadStatic);
        settings.Wads.Add(InMemoryWad.Create(wad));
    }
}
