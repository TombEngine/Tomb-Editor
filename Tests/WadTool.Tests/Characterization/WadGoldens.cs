using System.IO;
using TestSupport;

namespace WadTool.Tests.Characterization;

/// <summary>Where the goldens of the WadTool characterization tests live: in the source tree, so a regenerated file is the one to commit.</summary>
internal static class WadGoldens
{
    /// <summary>Gets the folder of the committed goldens.</summary>
    public static string Folder { get; } = Path.Combine(Golden.RepositoryRoot, "Tests", "WadTool.Tests", "Characterization", "Goldens");

    /// <summary>Compares a text with the golden of a case, or rewrites the golden when <c>TE_UPDATE_GOLDENS=1</c> is set.</summary>
    public static void Verify(string caseName, string actual)
        => Golden.Verify(Folder, caseName, actual);
}
