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

    private static string Refused(Action check)
        => Assert.ThrowsException<CommandInvalidArgumentsException>(check).Message;
}
