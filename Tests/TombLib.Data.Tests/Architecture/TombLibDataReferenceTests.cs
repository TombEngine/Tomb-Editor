using System.Reflection;
using System.Runtime.Versioning;
using TombLib.LevelData;

namespace TombLib.Data.Tests.Architecture;

/// <summary>
/// Keeps TombLib.Data a library that reads and writes levels and wads on every platform: it targets plain .NET, references no other assembly of the
/// suite, nothing that renders or draws a user interface, no native image decoder, and no assembly built for Windows only but the known ones. The
/// checks read what TombLib.Data references, so they give the same answer on every platform.
/// </summary>
[TestClass]
public class TombLibDataReferenceTests
{
    private static readonly Assembly s_data = typeof(Level).Assembly;

    // Assemblies that tie a library to a renderer, a user interface framework or a native image decoder. The image layer and the renderers sit in
    // TombLib and the libraries above it.
    private static readonly string[] s_forbiddenPrefixes =
    [
        "DirectXTexNet", "PresentationCore", "PresentationFramework", "SharpDX", "Silk.NET", "SkiaSharp", "System.Windows.Forms", "System.Xaml",
        "WindowsBase"
    ];

    // The referenced assemblies that are built for Windows only, with what TombLib.Data uses them for. The list only shrinks.
    private static readonly Dictionary<string, string> s_knownWindowsAssemblies = new(StringComparer.Ordinal)
    {
        ["NAudio.Flac"] = "WadSample reads FLAC samples with it; the package ships a build for Windows only.",
    };

    [TestMethod]
    public void TombLibData_TargetsPlainDotNet()
    {
        Assert.IsNotNull(s_data.GetCustomAttribute<TargetFrameworkAttribute>(), "TombLib.Data carries a target framework attribute.");
        Assert.IsFalse(IsWindowsOnly(s_data), "TombLib.Data must target plain .NET, not .NET for Windows.");
    }

    [TestMethod]
    public void TombLibData_ReferencesNoOtherAssemblyOfTheSuite()
    {
        string[] suite = [.. ReferencedNames().Where(name => name == "TombLib" || name.StartsWith("TombLib.", StringComparison.Ordinal)
            || name.StartsWith("TombEditor", StringComparison.Ordinal) || name.StartsWith("DarkUI", StringComparison.Ordinal))];

        Assert.AreEqual(0, suite.Length,
            "TombLib.Data is the bottom of the suite: the libraries and applications reference it, never the other way round. It references: "
            + string.Join(", ", suite));
    }

    [TestMethod]
    public void TombLibData_ReferencesNoRendererUserInterfaceOrNativeImageDecoder()
    {
        string[] forbidden = [.. ReferencedNames().Where(name => s_forbiddenPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))];

        Assert.AreEqual(0, forbidden.Length,
            "Reading and writing levels and wads needs no renderer, no user interface and no native image decoder; that code goes to TombLib or the "
            + "libraries above it. TombLib.Data references: " + string.Join(", ", forbidden));
    }

    [TestMethod]
    public void TombLibData_ReferencesNoWindowsOnlyAssembly_ButTheKnownOnes()
    {
        string[] windowsOnly = [.. s_data.GetReferencedAssemblies()
            .Where(IsWindowsOnlyReference)
            .Select(reference => reference.Name ?? string.Empty)
            .Order(StringComparer.Ordinal)];

        string[] unknown = [.. windowsOnly.Where(name => !s_knownWindowsAssemblies.ContainsKey(name))];
        string[] stale = [.. s_knownWindowsAssemblies.Keys.Where(name => !windowsOnly.Contains(name))];

        Assert.AreEqual(0, unknown.Length, "TombLib.Data references assemblies built for Windows only: " + string.Join(", ", unknown)
            + ". Use a library that runs on every platform, or put the code that needs it into TombLib.");
        Assert.AreEqual(0, stale.Length, "Remove these assemblies from the known Windows assemblies; TombLib.Data no longer references them as built "
            + "for Windows only: " + string.Join(", ", stale));
    }

    private static IEnumerable<string> ReferencedNames()
        => s_data.GetReferencedAssemblies().Select(reference => reference.Name ?? string.Empty);

    // A reference is judged by what every platform gets, not by the build that this platform loads. An assembly of the shared framework is part of .NET
    // on every platform, although the implementation that one platform runs is built for it (System.Console on Windows, for example). A package that
    // ships a build for each platform (runtimes/<rid>/lib) loads the build of this platform from the runtimes folder of the output.
    private static bool IsWindowsOnlyReference(AssemblyName reference)
    {
        string frameworkFolder = Path.GetDirectoryName(typeof(object).Assembly.Location) ?? string.Empty;

        if (File.Exists(Path.Combine(frameworkFolder, reference.Name + ".dll")))
            return false;

        Assembly assembly = Assembly.Load(reference);
        string relative = Path.GetRelativePath(AppContext.BaseDirectory, assembly.Location);

        return !relative.StartsWith("runtimes" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && IsWindowsOnly(assembly);
    }

    // A target framework for one platform, such as net10.0-windows, gives the assembly a target platform and a supported platform; the target
    // framework attribute names only .NET and its version.
    private static bool IsWindowsOnly(Assembly assembly)
    {
        IEnumerable<string> platforms = assembly.GetCustomAttributes<TargetPlatformAttribute>().Select(attribute => attribute.PlatformName)
            .Concat(assembly.GetCustomAttributes<SupportedOSPlatformAttribute>().Select(attribute => attribute.PlatformName));

        return platforms.Any(platform => platform.StartsWith("windows", StringComparison.OrdinalIgnoreCase));
    }
}
