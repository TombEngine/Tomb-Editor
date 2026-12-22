using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using WadTool.Services;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Services;

/// <summary>
/// The reference level of the program: a change is announced once on the messenger of the program, which the editors follow, the commands of the main window load and unload
/// through the service, unloading forgets the project of the next start, and a remembered project whose file is gone is not loaded.
/// </summary>
[TestClass]
public sealed class ReferenceLevelServiceTests
{
    [TestMethod]
    public void UnloadingForgetsTheProjectOfTheNextStart_AndEachChangeIsAnnouncedOnce()
    {
        using var scope = new ToolScope();
        var service = scope.Services.GetRequiredService<ReferenceLevelService>();
        var changes = Record(scope);
        var level = Level.CreateSimpleLevel();
        scope.Configuration.Tool_ReferenceProject = "remembered.prj2";
        service.Replace(level);
        service.Replace(level);

        Assert.AreSame(level, service.Level);
        Assert.AreEqual("remembered.prj2", scope.Configuration.Tool_ReferenceProject, "A level that the caller loaded leaves the remembered project to the caller.");

        service.Unload();
        service.Unload();

        Assert.IsNull(service.Level);
        Assert.AreEqual(string.Empty, scope.Configuration.Tool_ReferenceProject);
        CollectionAssert.AreEqual(new[] { new ReferenceLevelChangedMessage(null, level), new ReferenceLevelChangedMessage(level, null) }, changes,
            "The animation editor follows the reference level on these messages.");
    }

    [TestMethod]
    public void TheCommandsOfTheMainWindowLoadAndUnloadThroughTheService_WhichRemembersTheProjectAndAnnouncesEachChange()
    {
        using var scope = new ToolScope();
        var service = scope.Services.GetRequiredService<IReferenceLevelService>();
        var changes = Record(scope);
        string path = Path.Combine(Path.GetTempPath(), "wadtool-reference-" + System.Guid.NewGuid().ToString("N") + ".prj2");

        try
        {
            var written = Level.CreateSimpleLevel();
            written.Settings.LevelFilePath = path;
            Prj2Writer.SaveToPrj2(path, written);

            scope.Shell.LoadReference(path);

            Assert.IsNotNull(service.Level);
            Assert.AreEqual(path, scope.Configuration.Tool_ReferenceProject, "The project is loaded again at the next start.");

            var loaded = service.Level;

            scope.Shell.UnloadReference();

            Assert.IsNull(service.Level);
            Assert.AreEqual(string.Empty, scope.Configuration.Tool_ReferenceProject);
            CollectionAssert.AreEqual(new[] { new ReferenceLevelChangedMessage(null, loaded), new ReferenceLevelChangedMessage(loaded, null) }, changes);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ARememberedProjectThatCannotBeReadIsReported_AndTheProgramStartsWithoutIt(bool locked)
    {
        using var scope = new ToolScope();
        string path = Path.Combine(Path.GetTempPath(), "wadtool-reference-" + System.Guid.NewGuid().ToString("N") + ".prj2");

        try
        {
            File.WriteAllText(path, "This is no project.");
            scope.Configuration.Tool_ReferenceProject = path;

            using (locked ? new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None) : null)
                scope.Shell.LoadRememberedReference();

            Assert.IsNull(scope.Services.GetRequiredService<IReferenceLevelService>().Level);
            Assert.AreEqual(1, scope.Messages.Count);
            StringAssert.Contains(scope.Messages[0], Path.GetFileName(path));
            Assert.AreEqual(path, scope.Configuration.Tool_ReferenceProject, "The project may be readable again at the next start.");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void ARememberedProjectWhoseFileIsGoneIsNotLoaded()
    {
        using var scope = new ToolScope();
        var service = scope.Services.GetRequiredService<IReferenceLevelService>();
        var changes = Record(scope);

        scope.Configuration.Tool_ReferenceProject = Path.Combine(Path.GetTempPath(), "wadtool-missing-" + System.Guid.NewGuid().ToString("N") + ".prj2");

        Assert.IsFalse(service.LoadRememberedProject());

        scope.Configuration.Tool_ReferenceProject = string.Empty;

        Assert.IsFalse(service.LoadRememberedProject());
        Assert.IsNull(service.Level);
        Assert.AreEqual(0, changes.Count);
    }

    private static List<ReferenceLevelChangedMessage> Record(ToolScope scope)
    {
        var messages = new List<ReferenceLevelChangedMessage>();

        scope.Messenger.Register<List<ReferenceLevelChangedMessage>, ReferenceLevelChangedMessage>(messages, static (log, message) => log.Add(message));

        return messages;
    }
}
