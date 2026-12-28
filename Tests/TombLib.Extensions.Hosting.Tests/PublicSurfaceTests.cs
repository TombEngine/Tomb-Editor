using TestSupport;

namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The recorded public types of the libraries that extensions build against. A change of a record shows what it means for the extensions that exist: what is added needs a newer minor version of the
/// library, and what is taken away or gets another shape a newer major one, which no extension of today runs with.
/// </summary>
[TestClass]
public sealed class PublicSurfaceTests
{
    private static string Folder => Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Extensions.Hosting.Tests", "Goldens");

    [DataTestMethod]
    [DataRow("TombLib.Extensions")]
    [DataRow("TombEditor.Extensions")]
    [DataRow("WadTool.Extensions")]
    [DataRow("SoundTool.Extensions")]
    [DataRow("TombIDE.Extensions")]
    public void TheLibraryIsAsRecorded(string library)
        => Golden.Verify(Folder, library, PublicSurface.Describe(Path.Combine(AppContext.BaseDirectory, library + ".dll")));
}
