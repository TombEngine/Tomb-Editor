namespace TombLib.Data.Tests.Utils;

/// <summary>
/// The symbolic links that a test needs.
/// </summary>
internal static class TestLinks
{
    /// <summary>Makes a link to a file, or ends the test as inconclusive where no links can be made.</summary>
    /// <param name="link">The path of the link.</param>
    /// <param name="target">What it points at, which need not exist.</param>
    public static void Create(string link, string target)
    {
        try
        {
            File.CreateSymbolicLink(link, target);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Assert.Inconclusive("Links cannot be made here: " + exception.Message);
        }

        // Wine says that it has made one.
        if (new FileInfo(link).LinkTarget is null)
            Assert.Inconclusive("Links are not told apart here.");
    }

    /// <summary>Gives the path of a file over the network share that Windows has for each drive, or ends the test as inconclusive.</summary>
    /// <param name="file">The full path of a file that exists.</param>
    /// <returns>The path that starts with the name of this machine.</returns>
    public static string GetSharePath(string file)
    {
        string path = OperatingSystem.IsWindows() && file[1] == ':' ? @"\\localhost\" + file[0] + '$' + file[2..] : string.Empty;

        if (!File.Exists(path))
            Assert.Inconclusive("The drive has no share here.");

        return path;
    }
}
