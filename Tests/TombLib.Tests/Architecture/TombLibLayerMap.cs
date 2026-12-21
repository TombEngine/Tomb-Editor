namespace TombLib.Tests.Architecture;

/// <summary>
/// The library each part of <c>TombLib/TombLib</c> belongs to once TombLib is split into layered libraries. The folders keep their place on disk until the
/// split moves them; this map says where they are headed, so that new code lands in a layer that does not have to move again.
/// </summary>
internal static class TombLibLayerMap
{
    /// <summary>
    /// The folders (ending in <c>/</c>) and single files, relative to <c>TombLib/TombLib</c>, with their library. The longest matching entry wins, so a
    /// file entry overrides its folder. Every source file must match an entry.
    /// </summary>
    public static readonly IReadOnlyList<(string Path, TargetLibrary Library)> Entries =
    [
        ("Types/", TargetLibrary.Core),
        ("IO/", TargetLibrary.Core),

        ("Utils/", TargetLibrary.Core),
        ("Utils/Configuration.cs", TargetLibrary.TombLib),
        ("Utils/DirectoryUtils.cs", TargetLibrary.TombLib),
        ("Utils/FileSystemWatcherManager.cs", TargetLibrary.TombLib),
        ("Utils/LegacyInstallLocator.cs", TargetLibrary.TombLib),
        ("Utils/Logging.cs", TargetLibrary.TombLib),
        ("Utils/OldInstallScanner.cs", TargetLibrary.TombLib),
        ("Utils/PopupEnums.cs", TargetLibrary.TombLib),
        ("Utils/RecentFileList.cs", TargetLibrary.TombLib),
        ("Utils/ShellLauncher.cs", TargetLibrary.TombLib),
        ("Utils/SingleInstanceManagement.cs", TargetLibrary.TombLib),
        ("Utils/SuiteDataMigration.cs", TargetLibrary.TombLib),
        ("Utils/SuiteUserData.cs", TargetLibrary.TombLib),
        ("Utils/TaskbarProgress.cs", TargetLibrary.TombLib),
        ("Utils/Undo.cs", TargetLibrary.TombLib),

        // The image decoders that read in managed code sit with the image buffer; those that call a native library form the image layer on top.
        ("Imaging/", TargetLibrary.Core),
        ("Imaging/SkiaImageDecoder.cs", TargetLibrary.TombLib),

        // The SharpDX-free cameras, the spline and the material data sit with the renderer but need no device.
        ("Graphics/", TargetLibrary.TombLib),
        ("Graphics/ArcBallCamera.cs", TargetLibrary.Core),
        ("Graphics/Camera.cs", TargetLibrary.Core),
        ("Graphics/FreeCamera.cs", TargetLibrary.Core),
        ("Graphics/IRenderableObject.cs", TargetLibrary.Core),
        ("Graphics/Material.cs", TargetLibrary.Core),
        ("Graphics/Spline.cs", TargetLibrary.Core),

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
        ("LevelData/LevelSettingsWatcher.cs", TargetLibrary.TombLib),
        ("LevelData/Compilers/", TargetLibrary.Compilers),

        ("ResourcesC/", TargetLibrary.LevelData),

        ("Services/", TargetLibrary.TombLib),
        ("Input/", TargetLibrary.TombLib),
    ];

    /// <summary>Finds the library of a source file.</summary>
    /// <param name="path">The path relative to <c>TombLib/TombLib</c>, with forward slashes.</param>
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

/// <summary>A library of the split TombLib, with its rank: a library may use only itself and the libraries of a lower rank.</summary>
/// <param name="Rank">The position from the bottom, starting at 0.</param>
/// <param name="Name">The assembly name.</param>
/// <param name="Folders">Where new code of the library goes, as advice in failure messages.</param>
internal sealed record TargetLibrary(int Rank, string Name, string Folders)
{
    /// <summary>Platform-neutral primitives, IO, math, image buffers, textures, hashing, compression, engine catalogs and cameras.</summary>
    public static readonly TargetLibrary Core = new(0, "TombLib.Core", "Types/, IO/ or a pure file in Utils/");

    /// <summary>The wad model, WAD2 IO, wad and level imports, geometry import and export, and Lua properties.</summary>
    public static readonly TargetLibrary Wad = new(1, "TombLib.Wad", "Wad/, GeometryIO/ or LuaProperties/");

    /// <summary>The level model, sector geometry, PRJ2 and PRJ IO, NG triggers, visual scripting and analysis over the level model.</summary>
    public static readonly TargetLibrary LevelData = new(2, "TombLib.LevelData", "LevelData/ (analysis over the level model in LevelData/Analysis/)");

    /// <summary>The classic and TombEngine level compilers, with the pathfinding generators.</summary>
    public static readonly TargetLibrary Compilers
        = new(3, "TombLib.LevelData.Compilers", "LevelData/Compilers/ (pathfinding in LevelData/Compilers/Pathfinding/)");

    /// <summary>The Windows library on top: the SharpDX renderer and the support code of the applications.</summary>
    public static readonly TargetLibrary TombLib
        = new(4, "TombLib", "Graphics/ for the renderer; settings, process and UI code goes to TombLib.Workbench or the applications");

    /// <summary>Gets the libraries, lowest first.</summary>
    public static IReadOnlyList<TargetLibrary> All { get; } = [Core, Wad, LevelData, Compilers, TombLib];

    /// <inheritdoc/>
    public override string ToString()
        => Name;
}
