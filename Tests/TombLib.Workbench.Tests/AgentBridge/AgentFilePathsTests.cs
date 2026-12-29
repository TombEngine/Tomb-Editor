using System.IO;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The checks of the paths that agent commands take: a full path only, the extension of the file kind, a folder that exists, and an existing file replaced only when the agent says so.
/// </summary>
[TestClass]
public class AgentFilePathsTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "agent-paths-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void APathThatAnAgentCannotMeanForSureIsInvalid_WithAMessageThatSaysWhy()
    {
        string level = Path.Combine(_folder, "Cellar.prj2");

        File.WriteAllText(level, "level");

        StringAssert.Contains(Refused(() => AgentFilePaths.RequireExistingFile(null, "level file", ".prj2")), "required");
        StringAssert.Contains(Refused(() => AgentFilePaths.RequireExistingFile("Cellar.prj2", "level file", ".prj2")), "full path");
        StringAssert.Contains(Refused(() => AgentFilePaths.RequireExistingFile(Path.Combine(_folder, "Attic.prj2"), "level file", ".prj2")), "does not exist");
        StringAssert.Contains(Refused(() => AgentFilePaths.RequireExistingFile(Path.ChangeExtension(level, ".prj"), "level file", ".prj2")), ".prj2");
        StringAssert.Contains(Refused(() => AgentFilePaths.RequireWritablePath(Path.Combine(_folder, "Missing", "Cellar.prj2"), "level file", ".prj2")), "folder");

        Assert.AreEqual(level, AgentFilePaths.RequireExistingFile(level, "level file", ".PRJ2"), "The extension compares without case.");
        Assert.AreEqual(Path.Combine(_folder, "Attic.prj2"), AgentFilePaths.RequireWritablePath(Path.Combine(_folder, "Attic.prj2"), "level file", ".prj2"));
    }

    [TestMethod]
    public void AnExistingFileIsReplacedOnlyWithOverwrite()
    {
        string level = Path.Combine(_folder, "Cellar.prj2");

        AgentFilePaths.RequireFreeOrOverwrite(level, overwrite: false);
        File.WriteAllText(level, "level");

        StringAssert.Contains(Refused(() => AgentFilePaths.RequireFreeOrOverwrite(level, overwrite: false)), "overwrite");
        AgentFilePaths.RequireFreeOrOverwrite(level, overwrite: true);
    }

    [TestMethod]
    public void AFileIsTheSame_InEverySpellingOfItsPath()
    {
        string level = Path.Combine(_folder, "Cellar.prj2");

        // The file need not exist.
        Assert.IsTrue(AgentFilePaths.AreSameFile(level, Path.Combine(_folder, "Rooms", "..", "Cellar.prj2")));
        Assert.IsFalse(AgentFilePaths.AreSameFile(level, Path.Combine(_folder, "Rooms", "Cellar.prj2")));
        Assert.IsFalse(AgentFilePaths.AreSameFile(level, null));
        Assert.IsFalse(AgentFilePaths.AreSameFile(null, null));
    }

    [TestMethod]
    public void AFileIsTheSame_ThroughALink()
    {
        string folder = Path.Combine(_folder, "Levels"), level = Path.Combine(folder, "Cellar.prj2");
        string folderLink = Path.Combine(_folder, "Link"), fileLink = Path.Combine(_folder, "Short.prj2");

        Directory.CreateDirectory(folder);
        File.WriteAllText(level, "level");
        File.WriteAllText(Path.Combine(folder, "Attic.prj2"), "level");

        try
        {
            _ = Directory.CreateSymbolicLink(folderLink, folder);
            _ = File.CreateSymbolicLink(fileLink, level);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            Assert.Inconclusive("This machine cannot make a symbolic link: " + exception.Message);
        }

        // Wine says that it has made them.
        if (!Directory.Exists(folderLink) || !File.Exists(fileLink))
            Assert.Inconclusive("This machine makes no symbolic links.");

        Assert.IsTrue(AgentFilePaths.AreSameFile(level, Path.Combine(folderLink, "Cellar.prj2")));
        Assert.IsTrue(AgentFilePaths.AreSameFile(fileLink, level));
        Assert.IsTrue(AgentFilePaths.AreSameFile(Path.Combine(folderLink, "New.prj2"), Path.Combine(folder, "New.prj2")), "A file that is still to be written.");
        Assert.IsFalse(AgentFilePaths.AreSameFile(level, Path.Combine(folderLink, "Attic.prj2")));
    }

    private static string Refused(Action check)
        => Assert.ThrowsException<CommandInvalidArgumentsException>(check).Message;
}
