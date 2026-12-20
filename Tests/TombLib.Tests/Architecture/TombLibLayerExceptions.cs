namespace TombLib.Tests.Architecture;

/// <summary>
/// The uses of a higher layer and of platform-bound APIs that <c>TombLib/TombLib</c> still has. Each entry is a known debt with the change that removes
/// it. The lists only shrink: an entry whose use is gone fails the tests until it is deleted, and a new use is fixed in the code, not added here.
/// </summary>
internal static class TombLibLayerExceptions
{
    /// <summary>The files that still use types of a higher library, and those types.</summary>
    public static readonly IReadOnlyList<LayerException> Layering =
    [
        // Core files that still name level types.
        new("Utils/IDialogDescription.cs", "The unloadable-file dialog descriptions name level resources; they move to LevelData, the handler interfaces stay.",
            "TombLib.LevelData.LevelSettings", "TombLib.LevelData.LevelTexture", "TombLib.LevelData.ReferencedSoundCatalog", "TombLib.LevelData.ReferencedWad"),
        new("Utils/ImageC.cs", "Texture formats depend on the game version, which is declared with the level enumerations.",
            "TombLib.LevelData.TRVersion"),
        new("Utils/RectTransformation.cs", "TransformValueQuad takes a dictionary keyed by sector faces; it becomes an extension method in LevelData.",
            "TombLib.LevelData.SectorEnums.SectorFace"),
        new("Utils/ScriptingUtils.cs",
            "The visual scripting node parser shares the file with the Lua syntax helpers; the Lua part stays, the rest moves to LevelData.",
            "TombLib.LevelData.EventType", "TombLib.LevelData.VisualScripting.ArgumentLayout", "TombLib.LevelData.VisualScripting.ArgumentType",
            "TombLib.LevelData.VisualScripting.NodeFunction", "TombLib.LevelData.VisualScripting.TriggerNode",
            "TombLib.LevelData.VisualScripting.TriggerNodeAction", "TombLib.LevelData.VisualScripting.TriggerNodeArgument",
            "TombLib.LevelData.VisualScripting.TriggerNodeCondition"),
        new("Utils/Texture.cs", "BlendModeUserNames reads the level settings; it becomes an extension method in LevelData.",
            "TombLib.LevelData.LevelSettings", "TombLib.LevelData.TRVersion"),
        new("Wad/Catalog/TrCatalog.cs", "The engine catalogs are keyed by the game version, which is declared with the level enumerations.",
            "TombLib.LevelData.TRVersion"),
        new("Graphics/FreeCamera.cs", "The camera steps one sector at a time; the sector size becomes a constant below the level model.",
            "TombLib.LevelData.Level"),

        // Wad files that name the game version, which moves out of LevelData/Enumerations.cs into a file of its own below the wad model.
        new("Wad/IWadObject.cs", "Uses the game version.", "TombLib.LevelData.TRVersion"),
        new("Wad/Tr4Wad/Tr4WadOperations.cs", "Uses the game version.", "TombLib.LevelData.TRVersion"),
        new("Wad/TrLevels/TrLevel.cs", "Uses the game version.", "TombLib.LevelData.TRVersion"),
        new("Wad/TrLevels/TrLevelOperations.cs", "Uses the game version.", "TombLib.LevelData.TRVersion"),
        new("Wad/Wad2.cs", "Uses the game version.", "TombLib.LevelData.TRVersion"),
        new("Wad/Wad2Loader.cs", "Uses the game version.", "TombLib.LevelData.TRVersion"),
        new("Wad/WadMoveable.cs", "Uses the game version.", "TombLib.LevelData.TRVersion"),
        new("Wad/WadSpriteSequence.cs", "Uses the game version.", "TombLib.LevelData.TRVersion"),
        new("Wad/WadStatic.cs", "Uses the game version.", "TombLib.LevelData.TRVersion"),
        new("LuaProperties/LuaPropertyCatalog.cs", "Uses the game version.", "TombLib.LevelData.TRVersion"),

        // Wad files whose level-facing methods move to LevelData as extension methods.
        new("Wad/WadSample.cs", "CompileSamples reads the level settings.", "TombLib.LevelData.LevelSettings", "TombLib.LevelData.TRVersion"),
        new("Wad/WadSoundInfo.cs", "SampleCount reads the level settings.", "TombLib.LevelData.LevelSettings"),
        new("Wad/WadSounds.cs", "GetFormattedList reads the level.", "TombLib.LevelData.Level", "TombLib.LevelData.TRVersion"),
        new("GeometryIO/IOSettingsPresets.cs", "The presets scale by the sector size; it becomes a constant below the level model.", "TombLib.LevelData.Level"),

        // The level model reaching into the compilers and the renderer.
        new("LevelData/Room.cs",
            "GetGeometryStatistics counts compiled vertices and reads the GPU model of imported geometry; it moves next to the classic compiler.",
            "TombLib.Graphics.Model", "TombLib.LevelData.Compilers.LevelCompilerClassicTR", "TombLib.LevelData.Compilers.tr_room_vertex",
            "TombLib.LevelData.Compilers.tr_vertex"),
        new("LevelData/ImportedGeometry.cs", "Imported geometry holds its SharpDX model and texture; the GPU half moves to the renderer behind an interface.",
            "TombLib.Graphics.IVertex", "TombLib.Graphics.Mesh", "TombLib.Graphics.Model", "TombLib.Graphics.ModelType", "TombLib.Graphics.Submesh",
            "TombLib.Graphics.TextureLoad"),
        new("LevelData/Instances/ImportedGeometryInstance.cs", "Reads the GPU model of imported geometry.", "TombLib.Graphics.Model"),

        // The compilers read imported geometry from its GPU model.
        new("LevelData/Compilers/Rooms.cs", "Reads the meshes of imported geometry from its GPU model.", "TombLib.Graphics.Model"),
        new("LevelData/Compilers/TombEngine/Rooms.cs", "Reads the meshes of imported geometry from its GPU model.", "TombLib.Graphics.Model"),
    ];

    /// <summary>The files that already use a platform-bound API.</summary>
    public static readonly IReadOnlyList<PlatformException> Platform =
    [
        new(PlatformApi.SystemDrawing, "Decodes and encodes images through GDI+.", "Utils/ImageC.cs"),
        new(PlatformApi.SystemDrawing, "The octree quantizer reads pixels through GDI+ bitmaps.", "Utils/ImageQuantizer.cs"),
        new(PlatformApi.SystemDrawing, "The embedded images are decoded to GDI+ bitmaps.", "ResourcesC/ResourcesC.cs"),
        new(PlatformApi.SystemDrawing, "The TR1 to TR3 palette is quantized through a bitmap.", "LevelData/Compilers/Textures.cs"),
        new(PlatformApi.SystemDrawing, "Animated UV textures are resampled with GDI+ bicubic filtering, which compiled levels depend on byte for byte.",
            "LevelData/Compilers/Util/TexInfoManager.cs"),
        new(PlatformApi.SystemDrawing, "A debug build draws the texture atlas to an image.", "LevelData/Compilers/TombEngine/Textures.cs"),

        new(PlatformApi.SharpDX, "The Direct3D 11 renderer.",
            "Graphics/AnimatedModel.cs", "Graphics/BaseGizmo.cs", "Graphics/Frustum.cs", "Graphics/Mesh.cs", "Graphics/Model.cs", "Graphics/ObjectMesh.cs",
            "Graphics/ObjectVertex.cs", "Graphics/SharpDxConversions.cs", "Graphics/SolidVertex.cs", "Graphics/StaticModel.cs", "Graphics/TextureLoad.cs",
            "Graphics/WadRenderer.cs", "Graphics/Primitives/GeometricPrimitive.cs", "Graphics/Primitives/GeometricPrimitive.Circle.cs",
            "Graphics/Primitives/GeometricPrimitive.Cone.cs", "Graphics/Primitives/GeometricPrimitive.Cube.cs",
            "Graphics/Primitives/GeometricPrimitive.Cylinder.cs",
            "Graphics/Primitives/GeometricPrimitive.GridPlane.cs", "Graphics/Primitives/GeometricPrimitive.LinesCube.cs",
            "Graphics/Primitives/GeometricPrimitive.Sphere.cs", "Graphics/Primitives/GeometricPrimitive.Torus.cs"),
        new(PlatformApi.SharpDX, "SetStates applies the material to a device; it becomes an extension method in the renderer, the data stays.",
            "Graphics/Material.cs"),
        new(PlatformApi.SharpDX, "Imported geometry holds its SharpDX model and texture.", "LevelData/ImportedGeometry.cs"),

        new(PlatformApi.DirectXTexNet, "TombEngine textures are compressed to BCn formats.", "LevelData/Compilers/TombEngine/Textures.cs"),

        new(PlatformApi.MicrosoftWin32, "Reads the install locations of the legacy tools from the registry.", "Utils/LegacyInstallLocator.cs"),

        new(PlatformApi.NativeInterop, "Hands the command line to a running instance through a window message.", "Utils/SingleInstanceManagement.cs"),
        new(PlatformApi.NativeInterop, "Drives the taskbar progress and flashes the window through user32 and COM.", "Utils/TaskbarProgress.cs"),
    ];

    /// <summary>
    /// The files that <c>Utils/</c> already holds. A file added to <c>Utils/</c> must be pure: it may name no TombLib type outside its own file, so that it can go
    /// to any library. Code that needs the level, wad or renderer types belongs in their folders.
    /// </summary>
    public static readonly IReadOnlySet<string> ExistingUtilsFiles = new HashSet<string>(StringComparer.Ordinal)
    {
        "Utils/Cache.cs", "Utils/CatmullRomSpline.cs", "Utils/CollectionUtils.cs", "Utils/Collision.cs", "Utils/Configuration.cs", "Utils/DataVersion.cs",
        "Utils/DictionarySelect.cs", "Utils/DictionaryWhere.cs", "Utils/DirectoryUtils.cs", "Utils/FileFormat.cs", "Utils/FileSystemWatcherManager.cs",
        "Utils/Hash.cs", "Utils/IDialogDescription.cs", "Utils/IProgressReporter.cs", "Utils/ImageC.cs", "Utils/ImageQuantizer.cs", "Utils/LZ4.cs",
        "Utils/LegacyInstallLocator.cs", "Utils/Levenshtein.cs", "Utils/Logging.cs", "Utils/MathC.cs", "Utils/NaturalComparer.cs",
        "Utils/OldInstallScanner.cs", "Utils/PathC.cs", "Utils/PngWriter.cs", "Utils/PopupEnums.cs", "Utils/RecentFileList.cs", "Utils/RectPacker.cs",
        "Utils/RectPackerTree.cs", "Utils/RectTransformation.cs", "Utils/ReferenceEqualityComparer.cs", "Utils/ScriptingUtils.cs", "Utils/ShellLauncher.cs",
        "Utils/SingleInstanceManagement.cs", "Utils/SuiteDataMigration.cs", "Utils/SuiteUserData.cs", "Utils/Swap.cs", "Utils/TaskbarProgress.cs",
        "Utils/TextExtensions.cs", "Utils/Texture.cs", "Utils/Undo.cs", "Utils/Vector3SimdMath.cs", "Utils/VertexNormalAverageHelper.cs",
        "Utils/XmlUtils.cs", "Utils/ZLib.cs",
    };
}

/// <summary>A file that still uses types of a higher library.</summary>
/// <param name="file">The path relative to <c>TombLib/TombLib</c>, with forward slashes.</param>
/// <param name="reason">Why the use is there and what removes it.</param>
/// <param name="types">The namespace-qualified names of the higher types the file may still use.</param>
internal sealed class LayerException(string file, string reason, params string[] types)
{
    /// <summary>Gets the path relative to <c>TombLib/TombLib</c>.</summary>
    public string File { get; } = file;

    /// <summary>Gets why the use is there and what removes it.</summary>
    public string Reason { get; } = reason;

    /// <summary>Gets the namespace-qualified names of the higher types the file may still use.</summary>
    public IReadOnlyList<string> Types { get; } = types;
}

/// <summary>Files that already use a platform-bound API.</summary>
/// <param name="api">The API.</param>
/// <param name="reason">What the files use it for.</param>
/// <param name="files">The paths relative to <c>TombLib/TombLib</c>, with forward slashes.</param>
internal sealed class PlatformException(PlatformApi api, string reason, params string[] files)
{
    /// <summary>Gets the API.</summary>
    public PlatformApi Api { get; } = api;

    /// <summary>Gets what the files use the API for.</summary>
    public string Reason { get; } = reason;

    /// <summary>Gets the paths relative to <c>TombLib/TombLib</c>.</summary>
    public IReadOnlyList<string> Files { get; } = files;
}

/// <summary>An API that ties code to Windows or to a GPU, and so keeps it out of the platform-neutral libraries.</summary>
internal enum PlatformApi
{
    /// <summary>A GDI+ type of System.Drawing: anything but the primitives such as <c>Color</c>, <c>Point</c>, <c>Size</c> and <c>Rectangle</c>.</summary>
    SystemDrawing,

    /// <summary>The SharpDX Direct3D wrappers.</summary>
    SharpDX,

    /// <summary>The DirectXTex texture library, which ships Windows binaries only.</summary>
    DirectXTexNet,

    /// <summary>The Windows registry and the other <c>Microsoft.Win32</c> APIs.</summary>
    MicrosoftWin32,

    /// <summary>A direct call into native code: platform invoke or a COM import.</summary>
    NativeInterop,
}
