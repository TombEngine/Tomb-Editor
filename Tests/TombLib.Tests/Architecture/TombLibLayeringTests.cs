using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.Architecture;

/// <summary>
/// Keeps <c>TombLib/TombLib</c> on course for its split into layered libraries (<see cref="TombLibLayerMap"/>): no file may use a type of a higher
/// library, and Windows-only or GPU-bound APIs stay in the files that already use them. The known exceptions are listed in
/// <see cref="TombLibLayerExceptions"/>; that list only shrinks.
/// </summary>
[TestClass]
public class TombLibLayeringTests
{
    // Members of lower-layer types that hand out a type of a higher layer: reading one uses that type even when its name is never written.
    private static readonly (string Member, string DeclaringFile, string ExposedType)[] s_exposingMembers =
    [
        ("DirectXModel", "LevelData/ImportedGeometry.cs", "TombLib.Graphics.Model"),
        ("DirectXTexture", "LevelData/ImportedGeometry.cs", "SharpDX.Toolkit.Graphics.Texture2D"),
    ];

    // Folders where new code of a known kind goes, with the rules that keep it reusable.
    private static readonly PlacementRule[] s_placementRules =
    [
        new("LevelData/Analysis/", TargetLibrary.LevelData, ["System.Drawing.Color", "System.Drawing.Point"], AllowsNLog: false,
            "Analysis over the level model returns plain records that the editor and the agent answers share: use System.Numerics, Color and Point "
            + "at most, and put problems into the result instead of logging them."),
        new("LevelData/Compilers/Pathfinding/", TargetLibrary.Compilers, [], AllowsNLog: true,
            "The pathfinding generators work on compiled room data only: no image or drawing types."),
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
    public void EveryMapEntry_NamesAnExistingFolderOrFile()
    {
        string sourceRoot = TombLibSourceScan.GetSourceRoot();

        string[] stale = [.. TombLibLayerMap.Entries
            .Select(entry => entry.Path)
            .Where(path => path.EndsWith('/') ? !Directory.Exists(Path.Combine(sourceRoot, path)) : !File.Exists(Path.Combine(sourceRoot, path)))];

        Assert.AreEqual(0, stale.Length,
            "These TombLibLayerMap entries name folders or files that no longer exist; update or remove them:" + FormatList(stale));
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
        List<string> violations = [];

        foreach (PlacementRule rule in s_placementRules)
        {
            TargetLibrary? library = TombLibLayerMap.Find(rule.Folder + "File.cs");

            Assert.AreEqual(rule.Library, library, $"TombLibLayerMap must place {rule.Folder} in {rule.Library.Name}.");

            foreach (ScannedSourceFile file in Scan.Files.Where(file => file.Path.StartsWith(rule.Folder, StringComparison.Ordinal)))
            {
                string[] drawing = [.. file.DrawingTypes.Where(type => !rule.AllowedDrawingTypes.Contains(type)).Order(StringComparer.Ordinal)];

                if (drawing.Length > 0)
                    violations.Add($"{file.Path} uses {string.Join(", ", drawing)}. {rule.Advice}");

                if (!rule.AllowsNLog && file.Names("NLog"))
                    violations.Add($"{file.Path} uses NLog. {rule.Advice}");
            }
        }

        Assert.AreEqual(0, violations.Count, "Code in these folders must stay reusable outside the editor:" + FormatList(violations));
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
            + $"Code that needs it goes in {violation.TypeLibrary.Name}: {violation.TypeLibrary.Folders}.";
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

    private sealed record PlacementRule(string Folder, TargetLibrary Library, string[] AllowedDrawingTypes, bool AllowsNLog, string Advice);
}
