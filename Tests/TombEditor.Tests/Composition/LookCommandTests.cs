using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands.Navigation;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;

namespace TombEditor.Tests.Composition;

/// <summary>
/// <c>view.look</c>: a Query with its English texts that refuses a camera it cannot make before it draws, says so when there is no graphics device, and draws a picture of the size asked for
/// while the selection, the camera and the history of the user stay as they are.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LookCommandTests
{
    [TestMethod]
    public void TheLookIsAQueryWithItsEnglishTexts()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, [new(NavigationCommandIds.Look, CommandKind.Query, "Navigation.Look")]);
        });
    }

    [TestMethod]
    [DataRow("{}", DisplayName = "No camera")]
    [DataRow("{\"room\": 0, \"object\": {\"luaName\": \"anything\"}}", DisplayName = "A room and an object")]
    [DataRow("{\"room\": 0, \"target\": {\"x\": 0, \"y\": 0, \"z\": 0}}", DisplayName = "A room and a target")]
    [DataRow("{\"area\": {\"x0\": 1, \"z0\": 1, \"x1\": 2, \"z1\": 2}}", DisplayName = "An area without its room")]
    [DataRow("{\"position\": {\"x\": 0, \"y\": 0, \"z\": 0}}", DisplayName = "A position without a target")]
    [DataRow("{\"position\": {\"x\": 0, \"y\": 0, \"z\": 0}, \"target\": {\"x\": 0, \"y\": 0, \"z\": 0}}", DisplayName = "The camera on its target")]
    [DataRow("{\"position\": {\"x\": 0, \"y\": 0, \"z\": 0}, \"target\": {\"x\": 1024, \"y\": 0, \"z\": 0}, \"pitch\": 10}", DisplayName = "Two points and an angle")]
    [DataRow("{\"room\": 0, \"pitch\": 95}", DisplayName = "A pitch past straight down")]
    [DataRow("{\"room\": 0, \"fieldOfView\": 170}", DisplayName = "A field of view too wide")]
    [DataRow("{\"room\": 0, \"width\": 4096}", DisplayName = "A picture too wide")]
    [DataRow("{\"room\": 99}", DisplayName = "A room that does not exist")]
    [DataRow("{\"room\": 0, \"lara\": {\"x\": 1}}", DisplayName = "Half a sector for Lara")]
    [DataRow("{\"room\": 0, \"lara\": {\"x\": 0, \"z\": 0}}", DisplayName = "Lara in a wall")]
    [DataRow("{\"room\": 0, \"lara\": {\"x\": 1, \"z\": 1, \"position\": {\"x\": 1536, \"y\": 0, \"z\": 1536}}}", DisplayName = "A sector and an exact place for Lara")]
    public void ACameraThatCannotBeMadeIsRefusedBeforeTheDeviceIsAsked(string argumentsJson)
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            var devices = new RecordedDeviceSource(null);
            using var rig = GroupHostRig.Create(editor, configure: services => services.AddCoresWith<ILookServices, LookServices>(editor, devices));

            CommandRunResult result = RunAsAgent(rig, argumentsJson);

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, result.Outcome, result.Message);
            Assert.AreEqual(0, devices.Requests, "Nothing is drawn for a refused look.");
        });
    }

    [TestMethod]
    public void WithoutAGraphicsDeviceTheLookIsUnavailable_AndSaysWhy()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor, configure: services => services.AddCoresWith<ILookServices, LookServices>(editor, new RecordedDeviceSource(null)));

            CommandRunResult result = RunAsAgent(rig, "{\"room\": 0}");

            Assert.AreEqual(CommandRunOutcome.Unavailable, result.Outcome, result.Message);
            StringAssert.Contains(result.Message, "graphics device");

            CommandRunResult withLara = RunAsAgent(rig, "{\"room\": 0, \"lara\": {}}");

            Assert.AreEqual(CommandRunOutcome.Unavailable, withLara.Outcome, withLara.Message);
            StringAssert.Contains(withLara.Message, "Lara", "The level has no wad with her.");
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ALookAttachesAPictureOfTheSizeAskedFor_AndLeavesTheSelectionTheCameraAndTheHistoryOfTheUserAlone()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Set TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host with the validation layer installed.");

        StaUiThread.Run(() =>
        {
            using var device = new VkDevice(WindowSystem.Headless);
            using Editor editor = UndoTestSupport.CreateEditor(out ServiceProvider editorServices);
            using var rig = GroupHostRig.Create(editor, configure: services => services.AddCoresWith<ILookServices, LookServices>(editor, new RecordedDeviceSource(device)));
            Room room = editor.Level.Rooms[0] ?? throw new InvalidOperationException("The level has a room.");
            var view = new RecordingCameraView();
            using IDisposable attachment = editorServices.GetRequiredService<CameraRequests>().Attach(view);

            editor.SelectedSectors = new SectorSelection { Region = new RectangleInt2(1, 1, 1, 1) };

            SectorSelection selection = editor.SelectedSectors;
            CommandRunResult result = RunAsAgent(rig, "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 4, \"z1\": 4}, \"width\": 160, \"height\": 96, \"pitch\": 90, \"roomLabels\": true}");
            LookResult? answer = result.ReadValue<LookResult>();

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
            Assert.IsNotNull(answer);
            Assert.AreEqual((0, 160, 96, 90.0f), (answer.Room, answer.Width, answer.Height, answer.Pitch));
            CollectionAssert.Contains(answer.DrawnRooms.ToArray(), 0);
            Assert.AreEqual(answer.Image, result.Attachments.Single().Name);
            Assert.AreEqual("image/png", result.Attachments.Single().MediaType);

            Assert.AreSame(room, editor.SelectedRoom);
            Assert.AreEqual(selection, editor.SelectedSectors, "A look leaves the selection of the user alone.");
            Assert.AreEqual(0, view.Requests.Count, "A look never moves the camera of the 3D view.");
            Assert.IsFalse(editor.UndoManager.UndoPossible, "A look changes no level data.");
            Assert.AreEqual(0, device.ValidationErrorCount);
        });
    }

    private static CommandRunResult RunAsAgent(GroupHostRig rig, string argumentsJson)
        => rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(NavigationCommandIds.Look, argumentsJson)).GetAwaiter().GetResult();

    // Gives a device, or refuses as a machine without Vulkan does, and counts the requests.
    private sealed class RecordedDeviceSource(IRhiDevice? device) : IGraphicsDeviceSource
    {
        public int Requests { get; private set; }

        public IRhiDevice Get()
        {
            Requests++;

            return device ?? throw new InvalidOperationException("No Vulkan physical devices.");
        }
    }
}
