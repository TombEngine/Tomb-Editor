namespace TombLib.Tests.Architecture;

/// <summary>
/// The layered library each part of TombLib belongs to, and so the project that holds it: TombLib.Data holds the core, wad and level data libraries,
/// TombLib.Compilers the level compilers, and TombLib the top layer. The projects keep the same folders under the root namespace <c>TombLib</c>, so an
/// entry names a folder or file relative to the folder of its project, and new code lands in a layer, and a project, that it does not have to leave again.
/// </summary>
internal static class TombLibLayerMap
{
    /// <summary>
    /// The folders (ending in <c>/</c>) and single files, relative to the folder of their project, with their library. The longest matching entry wins,
    /// so a file entry overrides its folder. Every source file must match an entry, and sit in the project of its library.
    /// </summary>
    public static readonly IReadOnlyList<(string Path, TargetLibrary Library)> Entries =
    [
        ("Types/", TargetLibrary.Core),
        ("IO/", TargetLibrary.Core),

        ("Utils/", TargetLibrary.Core),
        ("Utils/Configuration.cs", TargetLibrary.TombLib),
        ("Utils/Logging.cs", TargetLibrary.TombLib),
        ("Utils/PopupEnums.cs", TargetLibrary.TombLib),
        ("Utils/RecentFileList.cs", TargetLibrary.TombLib),
        ("Utils/ShellLauncher.cs", TargetLibrary.TombLib),
        ("Utils/SingleInstanceManagement.cs", TargetLibrary.TombLib),
        ("Utils/Undo.cs", TargetLibrary.TombLib),

        // The notes for agents are a text file beside a level or a project, and need neither model.
        ("AgentNotes/", TargetLibrary.Core),

        // Where each tool keeps its user data, and how the data of an old install is found and carried over.
        ("UserData/", TargetLibrary.TombLib),

        // The image decoders that read in managed code sit with the image buffer; those that call a native library form the image layer on top.
        ("Imaging/", TargetLibrary.Core),
        ("Imaging/SkiaImageDecoder.cs", TargetLibrary.TombLib),
        ("Imaging/SkiaJpegEncoder.cs", TargetLibrary.TombLib),

        // The cameras, the spline, the material data and the triangles grouped by material sit with the renderer but need no device; imported
        // geometry and the geometry formats hold materials and submeshes as plain data.
        ("Graphics/", TargetLibrary.TombLib),
        ("Graphics/ArcBallCamera.cs", TargetLibrary.Core),
        ("Graphics/Camera.cs", TargetLibrary.Core),
        ("Graphics/FreeCamera.cs", TargetLibrary.Core),
        ("Graphics/IRenderableObject.cs", TargetLibrary.Core),
        ("Graphics/Material.cs", TargetLibrary.Core),
        ("Graphics/Spline.cs", TargetLibrary.Core),
        ("Graphics/Submesh.cs", TargetLibrary.Core),

        ("Wad/", TargetLibrary.Wad),
        ("Wad/Catalog/", TargetLibrary.Core),
        ("Wad/WadSoundPlayer.cs", TargetLibrary.TombLib),

        // The wad model imports and exports meshes through the geometry formats, so they share a library; room export needs the level model.
        ("GeometryIO/", TargetLibrary.Wad),
        ("GeometryIO/RoomGeometryExporter.cs", TargetLibrary.LevelData),

        ("LuaProperties/", TargetLibrary.Wad),

        ("NG/", TargetLibrary.LevelData),
        ("NG/NgEncryption.cs", TargetLibrary.Wad),

        ("LevelData/", TargetLibrary.LevelData),
        ("LevelData/AnimatedTextureSet.cs", TargetLibrary.Wad),
        ("LevelData/Compilers/", TargetLibrary.Compilers),

        ("AgentGuides/", TargetLibrary.LevelData),
        ("ResourcesC/", TargetLibrary.LevelData),

        ("Services/", TargetLibrary.TombLib),
        ("Input/", TargetLibrary.TombLib),
    ];

    /// <summary>Finds the library of a source file.</summary>
    /// <param name="path">The path relative to the folder of its project, with forward slashes.</param>
    /// <returns>The library of the longest matching entry, or <see langword="null"/> when no entry matches.</returns>
    public static TargetLibrary? Find(string path)
    {
        return Entries
            .Where(entry => entry.Path.EndsWith('/') ? path.StartsWith(entry.Path, StringComparison.Ordinal) : path == entry.Path)
            .OrderByDescending(entry => entry.Path.Length)
            .Select(entry => entry.Library)
            .FirstOrDefault();
    }
}

/// <summary>A library of the layered TombLib, with its rank: a library may use only itself and the libraries of a lower rank.</summary>
/// <param name="Rank">The position from the bottom, starting at 0.</param>
/// <param name="Name">The name of the library as an assembly of its own.</param>
/// <param name="Project">The project that compiles the library now: a folder under <c>TombLib/</c> named like its assembly.</param>
/// <param name="Folders">Where new code of the library goes, as advice in failure messages.</param>
internal sealed record TargetLibrary(int Rank, string Name, string Project, string Folders)
{
    /// <summary>Platform-neutral primitives, IO, math, image buffers, textures, hashing, compression, engine catalogs and cameras.</summary>
    public static readonly TargetLibrary Core = new(0, "TombLib.Core", "TombLib.Data", "Types/, IO/ or a pure file in Utils/");

    /// <summary>The wad model, WAD2 IO, wad and level imports, geometry import and export, and Lua properties.</summary>
    public static readonly TargetLibrary Wad = new(1, "TombLib.Wad", "TombLib.Data", "Wad/, GeometryIO/ or LuaProperties/");

    /// <summary>The level model, sector geometry, PRJ2 and PRJ IO, NG triggers, visual scripting and analysis over the level model.</summary>
    public static readonly TargetLibrary LevelData
        = new(2, "TombLib.LevelData", "TombLib.Data", "LevelData/ (analysis over the level model in LevelData/Analysis/)");

    /// <summary>The classic and TombEngine level compilers, with the pathfinding generators.</summary>
    public static readonly TargetLibrary Compilers
        = new(3, "TombLib.LevelData.Compilers", "TombLib.Compilers", "LevelData/Compilers/ (pathfinding in LevelData/Compilers/Pathfinding/)");

    /// <summary>
    /// The library on top: the renderer support, input, and the support code of the applications. Its project stands beside the compilers, not on them: it
    /// does not reference TombLib.Compilers (<see cref="TombLibProjectGraph"/>), so rendering and the WPF libraries above it do not reach the compilers.
    /// </summary>
    public static readonly TargetLibrary TombLib
        = new(4, "TombLib", "TombLib", "Graphics/ for the renderer; settings, process and UI code goes to TombLib.Workbench or the applications");

    /// <summary>Gets the libraries, lowest first.</summary>
    public static IReadOnlyList<TargetLibrary> All { get; } = [Core, Wad, LevelData, Compilers, TombLib];

    /// <inheritdoc/>
    public override string ToString()
        => Name;
}
