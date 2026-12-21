using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.IO;
using TombLib.LevelData;
using WadTool.Services;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Services;

/// <summary>
/// The reference level of the program: a change is announced once, the editors that still follow the hub of the tool object hear it, unloading forgets the project of the next start,
/// and a remembered project whose file is gone is not loaded.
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
        int editorEvents = 0;

        scope.Tool.EditorEventRaised += editorEvent =>
        {
            if (editorEvent is WadToolClass.ReferenceLevelChangedEvent)
                editorEvents++;
        };

        scope.Configuration.Tool_ReferenceProject = "remembered.prj2";
        service.Replace(level);
        service.Replace(level);

        Assert.AreSame(level, service.Level);
        Assert.AreEqual("remembered.prj2", scope.Configuration.Tool_ReferenceProject, "A level that the caller loaded leaves the remembered project to the caller.");

        service.Unload();
        service.Unload();

        Assert.IsNull(service.Level);
        Assert.AreEqual(string.Empty, scope.Configuration.Tool_ReferenceProject);
        CollectionAssert.AreEqual(new[] { new ReferenceLevelChangedMessage(null, level), new ReferenceLevelChangedMessage(level, null) }, changes);
        Assert.AreEqual(2, editorEvents, "The animation editor follows the reference level on the hub.");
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
