using System;
using System.IO;
using TestSupport;

namespace WadTool.Tests.Characterization;

/// <summary>Where the goldens of the WadTool characterization tests live: in the source tree, so a regenerated file is the one to commit.</summary>
internal static class WadGoldens
{
    private static readonly Lazy<string> s_folder = new(FindFolder);

    /// <summary>Gets the folder of the committed goldens.</summary>
    public static string Folder => s_folder.Value;

    /// <summary>Compares a text with the golden of a case, or rewrites the golden when <c>TE_UPDATE_GOLDENS=1</c> is set.</summary>
    public static void Verify(string caseName, string actual)
        => Golden.Verify(Folder, caseName, actual);

    private static string FindFolder()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
                return Path.Combine(directory.FullName, "WadTool.Tests", "Characterization", "Goldens");

            directory = directory.Parent;
        }

        throw new InvalidOperationException("The repository root (the folder of Tomb Editor.sln) was not found above " + AppContext.BaseDirectory);
    }
}
