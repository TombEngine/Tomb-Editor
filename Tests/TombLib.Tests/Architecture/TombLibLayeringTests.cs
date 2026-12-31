using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.Architecture;

/// <summary>
/// Keeps TombLib.Data, TombLib.Compilers and TombLib on course for the layered libraries of <see cref="TombLibLayerMap"/>: every file sits in the project
/// of its library, no file may use a type of a higher library, and Windows-only or GPU-bound APIs stay in the files that already use them. The known
/// exceptions are listed in <see cref="TombLibLayerExceptions"/>; that list only shrinks.
/// </summary>
[TestClass]
public class TombLibLayeringTests
{
    // Members of lower-layer types that hand out a type of a higher layer: reading one uses that type even when its name is never written. None
    // today: ImportedGeometry.LoadedModel, the last one, hands out the model of ImportedGeometry itself since the new renderer.
    private static readonly (string Member, string DeclaringFile, string ExposedType)[] s_exposingMembers = [];

    // Folders where new code of a known kind goes, with the rules that keep it reusable (section 7 of docs/tomblib-architecture.md). The
    // forbidden folders are checked by where a type is declared, not by the library it maps to: the cameras, Spline and Material of Graphics/
    // map to TombLib.Core, so the layer test alone lets them through, and Spline is not even in the TombLib.Graphics namespace.
    private static readonly PlacementRule[] s_placementRules =
    [
        new("LevelData/Analysis/", TargetLibrary.LevelData, ["System.Drawing.Color", "System.Drawing.Point"], AllowsNLog: false,
            ["Graphics/", "LevelData/Compilers/"],
            "Analysis over the level model returns plain records that the editor and the agent answers share: use the level and wad model, "
            + "System.Numerics, Color and Point at most, no renderer or compiler types, and put problems into the result instead of logging them."),
        new("LevelData/Compilers/Pathfinding/", TargetLibrary.Compilers, [], AllowsNLog: true, ["Graphics/"],
            "The pathfinding generators work on compiled room data only: no renderer, image or drawing types."),
        new("LevelData/SectorCollision/", TargetLibrary.LevelData, [], AllowsNLog: false, ["Graphics/", "LevelData/Compilers/"],
            "The floor and ceiling shapes that both compilers write and the slides are read from: no renderer, image, drawing or compiler types, and no "
            + "logging; the encoders report what they cannot write."),
        new("LevelData/Compilers/Collision/", TargetLibrary.Compilers, [], AllowsNLog: false, ["Graphics/"],
            "What both compilers read beside the shapes of the floors and ceilings: no renderer, image or drawing types, and no logging; the encoders "
            + "report what they cannot write."),
        new("LevelData/Compilers/Geometry/", TargetLibrary.Compilers, [], AllowsNLog: false, ["Graphics/"],
            "The room geometry faces and vertices that both compilers make of the level model: no renderer, image or drawing types, and no logging; "
            + "faces left out are reported through the compiler's progress reporter."),
        new("LevelData/Compilers/Lighting/", TargetLibrary.Compilers, [], AllowsNLog: false, ["Graphics/"],
            "The room light effects and vertex colors that both compilers work out from the level model: no renderer, image or drawing types, and "
            + "no logging; the compilers write the colors and flags in their own formats."),
        new("LevelData/Compilers/Objects/", TargetLibrary.Compilers, [], AllowsNLog: false, ["Graphics/"],
            "The tables of cameras, sinks, flyby cameras and sound sources and the trigger parameters that both compilers number from the level "
            + "model: no renderer, image or drawing types, and no logging; what is left out is reported through the compiler's progress reporter."),
        new("LevelData/Compilers/WadConversion/", TargetLibrary.Compilers, [], AllowsNLog: false, ["Graphics/"],
            "What both compilers take alike from the wads and the sound settings: no renderer, image or drawing types, and no logging; what is left "
            + "out is reported through the compiler's progress reporter."),
        new("LevelData/Compilers/TexturePacking/", TargetLibrary.Compilers, [], AllowsNLog: false, ["Graphics/"],
            "The texture and sprite packing that both compilers share works on pictures in memory: no renderer or drawing types, and no logging; the "
            + "texture managers report what they cannot pack."),
    ];

    private static TombLibSourceScan Scan
        => TombLibSourceScan.Instance;

    [TestMethod]
    public void EverySourceFile_BelongsToALibrary()
    {
        string[] unmapped = [.. Scan.Files.Where(file => TombLibLayerMap.Find(file.Path) is null).Select(file => file.Path)];

        Assert.AreEqual(0, unmapped.Length,
            "These files are in a folder that TombLibLayerMap does not place in a library. Put new code into an existing folder of the library it "
            + "belongs to, or add the folder to TombLibLayerMap.Entries:" + FormatList(unmapped));
    }

    [TestMethod]
    public void EverySourceFile_SitsInTheProjectOfItsLibrary()
    {
        string[] misplaced = [.. Scan.Files
            .Select(file => (File: file, Library: TombLibLayerMap.Find(file.Path)))
            .Where(file => file.Library is not null && file.Library.Project != file.File.Project)
            .Select(file => $"{file.File.Project}/{file.File.Path} belongs to {file.Library?.Name}, which {file.Library?.Project} compiles")];

        Assert.AreEqual(0, misplaced.Length,
            "TombLib.Data compiles the core, wad and level data libraries, TombLib.Compilers the level compilers and TombLib the top layer, each in the same "
            + "folders. Put these files into the same folder of the project of their library:" + FormatList(misplaced));
    }

    [TestMethod]
    public void EveryMapEntry_NamesAnExistingFolderOrFileOfItsProject()
    {
        string[] stale = [.. TombLibLayerMap.Entries
            .Where(entry => !Exists(Path.Combine(TombLibSourceScan.GetProjectRoot(entry.Library.Project), entry.Path)))
            .Select(entry => $"{entry.Path} in {entry.Library.Project}")];

        Assert.AreEqual(0, stale.Length,
            "These TombLibLayerMap entries name folders or files that do not exist in the project of their library; update or remove them:" + FormatList(stale));

        static bool Exists(string path)
            => path.EndsWith('/') ? Directory.Exists(path) : File.Exists(path);
    }

    [TestMethod]
    public void NoTombLibType_IsSplitAcrossLibraries()
    {
        string[] split = [.. Scan.TypeNames
            .Select(type => (Type: type, Libraries: Scan.GetDeclaringFiles(type).Select(TombLibLayerMap.Find).OfType<TargetLibrary>().Distinct().ToArray()))
            .Where(type => type.Libraries.Length > 1)
            .Select(type => $"{type.Type} is declared in {string.Join(", ", type.Libraries.Select(library => library.Name))}")];

        Assert.AreEqual(0, split.Length, "A partial type must stay in one library: keep its parts in folders of the same library." + FormatList(split));
    }

    [TestMethod]
    public void NoFile_UsesAHigherLibrary()
    {
        string[] violations = [.. FindLayerViolations()
            .Where(violation => !IsKnown(violation))
            .Select(FormatViolation)];

        Assert.AreEqual(0, violations.Length,
            "A library may use only itself and the libraries below it (" + string.Join(" < ", TargetLibrary.All.Select(library => library.Name))
            + "). Move the code up to the library of what it uses, or move what it uses down; do not add to TombLibLayerExceptions." + FormatList(violations));
    }

    [TestMethod]
    public void LayerExceptions_AreStillNeeded()
    {
        HashSet<(string File, string Type)> found = [.. FindLayerViolations().Select(violation => (violation.File, violation.Type))];

        string[] stale = [.. TombLibLayerExceptions.Layering
            .SelectMany(exception => exception.Types.Select(type => (exception.File, Type: type)))
            .Where(entry => !found.Contains(entry))
            .Select(entry => $"{entry.File} no longer uses {entry.Type}")];

        Assert.AreEqual(0, stale.Length, "Remove these entries from TombLibLayerExceptions.Layering; the list only shrinks:" + FormatList(stale));
    }

    [TestMethod]
    public void PlatformApis_StayInTheFilesThatAlreadyUseThem()
    {
        string[] violations = [.. FindPlatformUses()
            .Where(use => !IsKnown(use.Api, use.File))
            .Select(use => $"{use.File} uses {use.Api} ({use.Evidence}). {GetPlatformAdvice(use.Api)}")];

        Assert.AreEqual(0, violations.Length,
            "Windows-only and GPU-bound APIs keep code out of the platform-neutral libraries, so they stay in the files that already use them "
            + "(TombLibLayerExceptions.Platform)." + FormatList(violations));
    }

    [TestMethod]
    public void PlatformExceptions_AreStillNeeded()
    {
        HashSet<(PlatformApi Api, string File)> found = [.. FindPlatformUses().Select(use => (use.Api, use.File))];

        string[] stale = [.. TombLibLayerExceptions.Platform
            .SelectMany(exception => exception.Files.Select(file => (exception.Api, File: file)))
            .Where(entry => !found.Contains(entry))
            .Select(entry => $"{entry.File} no longer uses {entry.Api}")];

        Assert.AreEqual(0, stale.Length, "Remove these files from TombLibLayerExceptions.Platform; the list only shrinks:" + FormatList(stale));
    }

    [TestMethod]
    public void NativeImageDecoders_StayInTheTopLibrary()
    {
        string[] violations = [.. Scan.Files
            .Where(file => file.Names("SkiaSharp") && TombLibLayerMap.Find(file.Path) != TargetLibrary.TombLib)
            .Select(file => $"{file.Path} ({TombLibLayerMap.Find(file.Path)?.Name}) uses SkiaSharp")];

        Assert.AreEqual(0, violations.Length,
            "SkiaSharp calls a native library, so reading level and wad files must not need it: only the image layer in TombLib uses it, and its "
            + "decoders and encoders reach the libraries below through ImageDecoders.Add and ImageEncoders.Add." + FormatList(violations));
    }

    [TestMethod]
    public void NewUtilsFiles_UseNoOtherTombLibCode()
    {
        ScannedSourceFile[] utils = [.. Scan.Files.Where(file => file.Path.StartsWith("Utils/", StringComparison.Ordinal))];

        string[] violations = [.. utils
            .Where(file => !TombLibLayerExceptions.ExistingUtilsFiles.Contains(file.Path) && file.TypeReferences.Count > 0)
            .Select(file => $"{file.Path} uses {string.Join(", ", file.TypeReferences.Order(StringComparer.Ordinal))}")];

        string[] stale = [.. TombLibLayerExceptions.ExistingUtilsFiles.Where(path => utils.All(file => file.Path != path))];

        Assert.AreEqual(0, violations.Length,
            "A new file in Utils/ must be pure and name no other TombLib type, so it fits any library. Put code that needs level, wad or renderer types "
            + "in their folders (analysis over the level model in LevelData/Analysis/):" + FormatList(violations));

        Assert.AreEqual(0, stale.Length, "Remove these files from TombLibLayerExceptions.ExistingUtilsFiles; they are gone:" + FormatList(stale));
    }

    [TestMethod]
    public void AnalysisAndPathfindingCode_StaysPure()
    {
        foreach (PlacementRule rule in s_placementRules)
            Assert.AreEqual(rule.Library, TombLibLayerMap.Find(rule.Folder + "File.cs"), $"TombLibLayerMap must place {rule.Folder} in {rule.Library.Name}.");

        string[] violations = [.. FindPlacementViolations(Scan)];

        Assert.AreEqual(0, violations.Length, "Code in these folders must stay reusable outside the editor:" + FormatList(violations));
    }

    [TestMethod]
    public void PlacementRules_CatchRendererAndCompilerTypes_WhateverLibraryTheyMapTo()
    {
        const string spline = "namespace TombLib { public class Spline { } }";
        const string material = "namespace TombLib.Graphics { public class Material { } }";
        const string compiler = "namespace TombLib.LevelData.Compilers { public class LevelCompilerClassicTR { } }";
        const string level = "namespace TombLib.LevelData { public class Level { } }";

        const string analysis = """
            using TombLib.Graphics;
            using TombLib.LevelData.Compilers;

            namespace TombLib.LevelData.Analysis;

            public record Reach(Level Level, Spline Path, Material Tint, LevelCompilerClassicTR Compiler);
            """;

        const string pathfinding = """
            namespace TombLib.LevelData.Compilers.Pathfinding;

            public record Box(LevelCompilerClassicTR Compiler, Graphics.Material Tint);
            """;

        TombLibSourceScan scan = TombLibSourceScan.Parse(
        [
            ("Graphics/Spline.cs", spline), ("Graphics/Material.cs", material), ("LevelData/Compilers/LevelCompilerClassicTR.cs", compiler),
            ("LevelData/Level.cs", level), ("LevelData/Analysis/Reach.cs", analysis), ("LevelData/Compilers/Pathfinding/Box.cs", pathfinding)
        ]);

        string[] violations = [.. FindPlacementViolations(scan)];

        Assert.AreEqual(2, violations.Length, FormatList(violations));
        StringAssert.StartsWith(violations[0], "LevelData/Analysis/Reach.cs uses TombLib.Graphics.Material, "
            + "TombLib.LevelData.Compilers.LevelCompilerClassicTR, TombLib.Spline, declared in Graphics/ or LevelData/Compilers/.");
        StringAssert.StartsWith(violations[1],
            "LevelData/Compilers/Pathfinding/Box.cs uses TombLib.Graphics.Material, declared in Graphics/.");
    }

    private static IEnumerable<string> FindPlacementViolations(TombLibSourceScan scan)
    {
        foreach (PlacementRule rule in s_placementRules)
        {
            foreach (ScannedSourceFile file in scan.Files.Where(file => file.Path.StartsWith(rule.Folder, StringComparison.Ordinal)))
            {
                string[] forbidden = [.. file.TypeReferences
                    .Where(type => scan.GetDeclaringFiles(type).Any(rule.IsForbiddenSource))
                    .Order(StringComparer.Ordinal)];

                if (forbidden.Length > 0)
                {
                    yield return $"{file.Path} uses {string.Join(", ", forbidden)}, declared in {string.Join(" or ", rule.ForbiddenFolders)}. "
                        + rule.Advice;
                }

                string[] drawing = [.. file.DrawingTypes.Where(type => !rule.AllowedDrawingTypes.Contains(type)).Order(StringComparer.Ordinal)];

                if (drawing.Length > 0)
                    yield return $"{file.Path} uses {string.Join(", ", drawing)}. {rule.Advice}";

                if (!rule.AllowsNLog && file.Names("NLog"))
                    yield return $"{file.Path} uses NLog. {rule.Advice}";
            }
        }
    }

    private static IEnumerable<LayerViolation> FindLayerViolations()
    {
        foreach (ScannedSourceFile file in Scan.Files)
        {
            if (TombLibLayerMap.Find(file.Path) is not TargetLibrary library)
                continue;

            foreach (string type in file.TypeReferences)
            {
                string[] declaringFiles = [.. Scan.GetDeclaringFiles(type)];
                TargetLibrary? typeLibrary = declaringFiles.Select(TombLibLayerMap.Find).OfType<TargetLibrary>().MinBy(candidate => candidate.Rank);

                if (typeLibrary is null || typeLibrary.Rank <= library.Rank)
                    continue;

                string more = declaringFiles.Length > 1 ? $" and {declaringFiles.Length - 1} more files" : string.Empty;
                yield return new LayerViolation(file.Path, library, type, typeLibrary, $"declared in {declaringFiles[0]}{more}");
            }

            foreach ((string member, string declaringFile, string exposedType) in s_exposingMembers)
            {
                if (file.Path == declaringFile || !file.Identifiers.Contains(member))
                    continue;

                TargetLibrary? typeLibrary = Scan.GetDeclaringFiles(exposedType).Select(TombLibLayerMap.Find).OfType<TargetLibrary>().FirstOrDefault()
                    ?? TargetLibrary.TombLib;

                if (typeLibrary.Rank > library.Rank && !file.TypeReferences.Contains(exposedType))
                    yield return new LayerViolation(file.Path, library, exposedType, typeLibrary, $"reached through {member} of {declaringFile}");
            }
        }
    }

    private static bool IsKnown(LayerViolation violation)
        => TombLibLayerExceptions.Layering.Any(exception => exception.File == violation.File && exception.Types.Contains(violation.Type));

    private static string FormatViolation(LayerViolation violation)
    {
        return $"{violation.File} ({violation.Library.Name}) uses {violation.Type} ({violation.TypeLibrary.Name}, {violation.Origin}). "
            + $"Code that needs it goes in {violation.TypeLibrary.Name}, in {violation.TypeLibrary.Project}: {violation.TypeLibrary.Folders}.";
    }

    private static IEnumerable<(PlatformApi Api, string File, string Evidence)> FindPlatformUses()
    {
        foreach (ScannedSourceFile file in Scan.Files)
        {
            string[] gdi = [.. file.DrawingTypes.Where(type => !TombLibSourceScan.DrawingPrimitiveTypeNames.Contains(type)).Order(StringComparer.Ordinal)];

            if (gdi.Length > 0)
                yield return (PlatformApi.SystemDrawing, file.Path, string.Join(", ", gdi));

            if (file.Names("SharpDX"))
                yield return (PlatformApi.SharpDX, file.Path, GetNamesUnder(file, "SharpDX"));

            if (file.Names("DirectXTexNet"))
                yield return (PlatformApi.DirectXTexNet, file.Path, GetNamesUnder(file, "DirectXTexNet"));

            if (file.Names("Microsoft.Win32"))
                yield return (PlatformApi.MicrosoftWin32, file.Path, GetNamesUnder(file, "Microsoft.Win32"));

            if (file.UsesNativeInterop)
                yield return (PlatformApi.NativeInterop, file.Path, "a native method or COM import");
        }
    }

    private static string GetNamesUnder(ScannedSourceFile file, string root)
    {
        return string.Join(", ", file.NameChains
            .Where(chain => chain == root || chain.StartsWith(root + ".", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Take(3));
    }

    private static bool IsKnown(PlatformApi api, string file)
        => TombLibLayerExceptions.Platform.Any(exception => exception.Api == api && exception.Files.Contains(file));

    private static string GetPlatformAdvice(PlatformApi api)
    {
        return api switch
        {
            PlatformApi.SystemDrawing => "Use the System.Drawing primitives (Color, Point, Size, Rectangle) and ImageC for pixels; image decoding through GDI+ "
                + "stays where it is.",
            PlatformApi.SharpDX => "Keep the level and wad model on plain data (System.Numerics); rendering code goes to TombLib.Rendering.",
            PlatformApi.DirectXTexNet => "Texture compression stays in the TombEngine compiler's texture file.",
            PlatformApi.MicrosoftWin32 => "Registry and other Windows-only code belongs in the applications or TombLib.Workbench, not in TombLib.",
            PlatformApi.NativeInterop => "Native calls belong in the applications, TombLib.WPF or an IDEKit package, not in TombLib.",
            _ => string.Empty
        };
    }

    private static string FormatList(IEnumerable<string> items)
        => string.Concat(items.Select(item => Environment.NewLine + "  " + item));

    private sealed record LayerViolation(string File, TargetLibrary Library, string Type, TargetLibrary TypeLibrary, string Origin);

    private sealed record PlacementRule(
        string Folder, TargetLibrary Library, string[] AllowedDrawingTypes, bool AllowsNLog, string[] ForbiddenFolders, string Advice)
    {
        public bool IsForbiddenSource(string path)
            => ForbiddenFolders.Any(folder => path.StartsWith(folder, StringComparison.Ordinal));
    }
}
