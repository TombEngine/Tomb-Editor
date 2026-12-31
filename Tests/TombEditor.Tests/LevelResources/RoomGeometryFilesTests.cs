using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Commands;
using TombEditor.LevelResources;
using TombEditor.Notifications;
using TombEditor.Tests.RoomStructureUndo;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.LevelResources;

/// <summary>
/// The export of rooms to a geometry file and their import (<see cref="RoomGeometryFiles"/>): a file that cannot be written is told to the user, and an import leaves unsaved changes only when it did its work.
/// </summary>
[TestClass]
public sealed class RoomGeometryFilesTests
{
    [TestMethod]
    [DataRow("room.obj")]
    [DataRow("room.mqo")]
    [DataRow("room.dae")]
    [DataRow("room.gltf")]
    public void AnExportTellsTheUser_WhetherItsFileWasWritten(string fileName)
    {
        using var scenario = new RoomStructureScenario();
        DirectoryInfo folder = Directory.CreateTempSubdirectory("RoomGeometryFilesTests");
        var messages = new List<NotificationPostedMessage>();

        scenario.Workspace.Hear(raised =>
        {
            if (raised is NotificationPostedMessage message)
                messages.Add(message);
        });

        try
        {
            string path = Path.Combine(folder.FullName, fileName);
            string blockedPath = Path.Combine(folder.FullName, "blocked_" + fileName);

            // No program can write a file where a folder has its name.
            Directory.CreateDirectory(blockedPath);
            TextureFloor(scenario, folder.FullName);

            Export(scenario, path);
            Export(scenario, blockedPath);

            Assert.IsTrue(new FileInfo(path).Length > 0);
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        CollectionAssert.AreEqual(new[] { PopupType.Info, PopupType.Error }, messages.Select(static message => message.Type).ToArray(),
            string.Join('\n', messages.Select(static message => message.Text)));
    }

    [TestMethod]
    public void AnExportOnAThreadOfItsOwn_TellsTheUserOnTheUiThread()
        => StaUiThread.Run(() =>
        {
            using var scenario = new RoomStructureScenario(context: new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            DirectoryInfo folder = Directory.CreateTempSubdirectory("RoomGeometryFilesTests");
            var heard = new List<(PopupType Type, int Thread)>();

            scenario.Workspace.Hear(raised =>
            {
                if (raised is NotificationPostedMessage message)
                    heard.Add((message.Type, Environment.CurrentManagedThreadId));
            });

            try
            {
                string path = Path.Combine(folder.FullName, "room.obj");

                TextureFloor(scenario, folder.FullName);
                StaUiThread.Wait(Task.Factory.StartNew(() => Export(scenario, path), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default), TimeSpan.FromSeconds(30));
            }
            finally
            {
                folder.Delete(recursive: true);
            }

            Assert.AreEqual((PopupType.Info, Environment.CurrentManagedThreadId), heard.Single(), "The message is shown before the thread of the export goes on.");
        });

    [TestMethod]
    public void AnImportOfRooms_LeavesUnsavedChangesAndIsOneUndoStep()
    {
        using var scenario = new RoomStructureScenario();
        DirectoryInfo folder = Directory.CreateTempSubdirectory("RoomGeometryFilesTests");

        try
        {
            string path = Path.Combine(folder.FullName, "room.obj");

            WriteModel(folder.FullName, "TeRoom_0");
            scenario.Workspace.Document.MarkSaved();
            Assert.IsTrue(scenario.Workspace.Get<RoomGeometryFiles>().Import(path).IsDone);
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        Assert.IsTrue(scenario.Room0.Objects.OfType<ImportedGeometryInstance>().Any());
        Assert.IsTrue(scenario.Workspace.Document.HasUnsavedChanges);

        AssertOneStep(scenario);
    }

    [TestMethod]
    [DataRow(null, DisplayName = "No file")]
    [DataRow("Stone", DisplayName = "A mesh that names no room")]
    [DataRow("TeRoom_7", DisplayName = "A room that the level does not have")]
    [DataRow("Room_0_TeRoom_7", DisplayName = "Two rooms, and the level does not have the second one")]
    public void AnImportOfRoomsThatFails_LeavesTheLevelAsItWas(string? mesh)
    {
        using var scenario = new RoomStructureScenario();
        DirectoryInfo folder = Directory.CreateTempSubdirectory("RoomGeometryFilesTests");

        try
        {
            string path = Path.Combine(folder.FullName, "room.obj");

            if (mesh is not null)
                WriteModel(folder.FullName, mesh);

            scenario.Workspace.Document.MarkSaved();

            CommandEnd end = scenario.Workspace.Get<RoomGeometryFiles>().Import(path);

            Assert.AreEqual("Unable to import rooms from geometry.", Assert.ThrowsException<CommandUnavailableException>(end.EndRun).Message);
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        Assert.AreEqual(0, scenario.Level.Settings.ImportedGeometries.Count);
        Assert.IsFalse(scenario.Workspace.Document.HasUnsavedChanges);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AnExport_IsDoneWhenItsFileIsWritten_ForThoseWhoWait()
    {
        using var scenario = new RoomStructureScenario();
        DirectoryInfo folder = Directory.CreateTempSubdirectory("RoomGeometryFilesTests");

        try
        {
            TextureFloor(scenario, folder.FullName);

            string path = Path.Combine(folder.FullName, "room.obj");

            Export(path).GetAwaiter().GetResult();
            Assert.IsTrue(File.Exists(path));

            CommandUnavailableException failure = Assert.ThrowsException<CommandUnavailableException>(
                () => Export(Path.Combine(folder.FullName, "missing", "room.obj")).GetAwaiter().GetResult());

            Assert.IsInstanceOfType(failure.InnerException, typeof(ReportedFailureException));
            StringAssert.StartsWith(failure.Message, "There was an error exporting room(s): ");
        }
        finally
        {
            folder.Delete(recursive: true);
        }

        async Task Export(string path)
        {
            var commands = scenario.Workspace.Get<RoomFileInteractiveCommands>();
            var work = CommandWork.Follow();
            CommandEnd end = commands.WriteInBackground([scenario.Room0], BaseGeometryExporter.CreateForFile(path, new IOGeometrySettings(), static _ => string.Empty), path);

            Assert.IsTrue(end.IsDone);
            end.EndRun();
            await work.WaitAsync();
        }
    }

    private static void WriteModel(string folder, string mesh)
    {
        ImageC.CreateNew(4, 4).SaveToFile(Path.Combine(folder, "texture.png"));
        File.WriteAllText(Path.Combine(folder, "room.mtl"), "newmtl tile\nmap_Kd texture.png\n");
        File.WriteAllText(Path.Combine(folder, "room.obj"), $"mtllib room.mtl\no {mesh}\nv 0 0 0\nv 1 0 0\nv 0 0 1\nvt 0 0\nusemtl tile\nf 1/1 2/1 3/1\n");
    }

    private static void AssertOneStep(RoomStructureScenario scenario)
    {
        scenario.Workspace.Undo.Undo();

        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
        Assert.AreEqual(0, scenario.Level.Settings.ImportedGeometries.Count);
        Assert.AreEqual(0, scenario.Room0.Objects.OfType<ImportedGeometryInstance>().Count());

        scenario.Workspace.Undo.Redo();

        Assert.AreEqual(1, scenario.Level.Settings.ImportedGeometries.Count);
        Assert.AreEqual(1, scenario.Room0.Objects.OfType<ImportedGeometryInstance>().Count(instance => instance.Model == scenario.Level.Settings.ImportedGeometries[0]));
    }

    private static void Export(RoomStructureScenario scenario, string path)
        => scenario.Workspace.Get<RoomGeometryFiles>().Export([scenario.Room0], BaseGeometryExporter.CreateForFile(path, new IOGeometrySettings(), static _ => string.Empty), path);

    // Only rooms with a texture are exported.
    private static void TextureFloor(RoomStructureScenario scenario, string folder)
    {
        string path = Path.Combine(folder, "texture.png");

        ImageC.CreateNew(256, 256).SaveToFile(path);

        TextureArea texture = FaceTextures.Tile;
        texture.Texture = new LevelTexture(scenario.Level.Settings, path);

        scenario.Room0.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, texture);
        scenario.Room0.BuildGeometry();
    }
}
