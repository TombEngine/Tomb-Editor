using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Threading.Tasks;
using TestSupport;
using TombLib.GeometryIO;
using WadTool.Operations;
using WadTool.Tests.Characterization;

namespace WadTool.Tests;

/// <summary>
/// The mesh export of the window writes the file on the thread pool and reports to the user through the synchronization context of the
/// thread that started it: the messages of the tool need that context, and a thread of the pool has none, so a report from there would end
/// the process.
/// </summary>
[TestClass]
public class WadActionsMeshExportTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    [TestMethod]
    [DataRow("Cube.obj")]
    [DataRow("Cube.gltf")]
    [DataRow("Cube.dae")]
    [DataRow("Cube.x3d")]
    public void AFileThatCannotBeWrittenIsNotTheFaultOfTheMesh(string name)
    {
        string folder = CreateFolder();
        string blocked = Path.Combine(folder, name);
        var context = new QueuedSynchronizationContext();

        try
        {
            Directory.CreateDirectory(blocked);

            using var scope = new ToolScope(context);
            Task export = WadMeshFiles.ExportInBackground(WadPlaceholderMesh.Create("Cube"), scope.Notifications, blocked, ExportSettings());

            Assert.IsTrue(export.Wait(s_timeout), "The export ends.");
            Assert.IsTrue(context.RunPending(s_timeout), "The report was posted to the context of the caller.");
            StringAssert.StartsWith(scope.Messages.Single(), "Error: There was an error exporting 3D model.\nException: ");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public void AnExportThatFailsOnTheWorkerIsReportedAsAnError_ThroughTheContextOfTheCaller()
    {
        string folder = CreateFolder();
        var context = new QueuedSynchronizationContext();

        try
        {
            using var scope = new ToolScope(context);
            string missingFolderFile = Path.Combine(folder, "Missing", "Cube.obj");

            Task export = WadMeshFiles.ExportInBackground(WadPlaceholderMesh.Create("Cube"), scope.Notifications, missingFolderFile, ExportSettings());

            Assert.IsTrue(export.Wait(s_timeout), "The export ends.");
            Assert.IsTrue(export.IsCompletedSuccessfully, "The failure of the exporter is caught on the worker.");
            Assert.AreEqual(0, scope.Messages.Count, "Nothing is shown before the context of the caller runs the report.");

            Assert.IsTrue(context.RunPending(s_timeout), "The report was posted to the context of the caller.");
            Assert.AreEqual(1, scope.Messages.Count);
            StringAssert.StartsWith(scope.Messages[0], "Error: There was an error exporting 3D model.\nException: ");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public void AGoodMeshIsWritten_WithoutAnyMessage()
    {
        string folder = CreateFolder();
        var context = new QueuedSynchronizationContext();

        try
        {
            using var scope = new ToolScope(context);
            string file = Path.Combine(folder, "Cube.obj");

            Task export = WadMeshFiles.ExportInBackground(WadPlaceholderMesh.Create("Cube"), scope.Notifications, file, ExportSettings());

            Assert.IsTrue(export.Wait(s_timeout), "The export ends.");
            Assert.IsTrue(export.IsCompletedSuccessfully);
            Assert.IsFalse(context.RunPending(TimeSpan.Zero), "Nothing is reported.");
            Assert.AreEqual(0, scope.Messages.Count);
            Assert.IsTrue(new FileInfo(file).Length > 0, "The 3D file is written.");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static IOGeometrySettings ExportSettings()
        => IOSettingsPresets.GeometryExportSettingsPresets[0].Settings with { Export = true };

    private static string CreateFolder()
        => Directory.CreateTempSubdirectory("WadToolMeshExport").FullName;
}
