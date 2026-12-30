using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// Another path to a folder.
/// </summary>
internal static class FolderLink
{
    /// <summary>Makes a link to a folder. A machine that cannot make one makes the test inconclusive.</summary>
    /// <param name="link">The path of the link, which is not there yet.</param>
    /// <param name="folder">The folder.</param>
    public static void Create(string link, string folder)
    {
        try
        {
            _ = Directory.CreateSymbolicLink(link, folder);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            Assert.Inconclusive("This machine cannot make a symbolic link: " + exception.Message);
        }

        // Wine says that it has made one.
        if (!Directory.Exists(link))
            Assert.Inconclusive("This machine makes no symbolic links.");
    }
}
