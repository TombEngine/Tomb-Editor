#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Numerics;
using TestSupport;
using TombLib.Graphics;
using TombLib.Wad;
using WadTool.Features.Dialogs.StaticEditor;
using WadTool.Tests.Characterization;

namespace WadTool.Tests;

/// <summary>
/// The static editor works on a copy of the static (DECISIONS-SUITE G.25): Cancel leaves the lights of the object as they were, and Save puts the edited ones in. The tests drive the real
/// view model without its viewport (the graphics device is not needed to build it); Save is tested through the part of it that needs no viewport.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolStaticEditorTests
{
    [TestMethod]
    public void CancelLeavesTheLightsOfTheObjectAsTheyWere()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var (wad, original) = Arrange(host);
            var editor = new StaticEditorWindowViewModel(host.Tool, DeviceManager.DefaultDeviceManager, wad, original);

            Assert.AreNotSame(original.Lights, editor.WorkingStatic.Lights, "The working copy has a list of its own.");
            Assert.AreNotSame(original.Lights[0], editor.WorkingStatic.Lights[0], "And lights of its own.");

            Edit(editor.WorkingStatic);
            editor.CancelCommand.Execute(null);

            Assert.AreEqual(false, editor.DialogResult);
            AssertUntouched(original);
            Assert.IsFalse(host.Tool.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void SavePutsTheEditedLightsIntoTheWad_AndTheEditorNoLongerSharesThemWithIt()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var (wad, original) = Arrange(host);
            var editor = new StaticEditorWindowViewModel(host.Tool, DeviceManager.DefaultDeviceManager, wad, original);

            Edit(editor.WorkingStatic);
            editor.CommitToWad();

            var saved = wad.Statics[new WadStaticId(5)];

            Assert.AreEqual(true, editor.DialogResult);
            Assert.IsTrue(host.Tool.HasUnsavedChanges);
            Assert.AreEqual(2, saved.Lights.Count);
            Assert.AreEqual(0.9f, saved.Lights[0].Intensity);
            Assert.AreEqual(4.0f, saved.Lights[0].Radius);
            Assert.AreEqual(new Vector3(7.0f, 8.0f, 9.0f), saved.Lights[0].Position);
            AssertUntouched(original);
        });
    }

    private static (Wad2 Wad, WadStatic Static) Arrange(WadToolTestHost host)
    {
        var wad = WadFixture.Create();
        var original = wad.Statics[new WadStaticId(5)];

        original.Lights.Clear();
        original.Lights.Add(new WadLight(new Vector3(1.0f, 2.0f, 3.0f), 4.0f, 0.5f));
        original.Lights.Add(new WadLight(new Vector3(4.0f, 5.0f, 6.0f), 8.0f, 0.25f));
        host.Tool.DestinationWad = wad;
        host.Tool.ToggleUnsavedChanges(false);

        return (wad, original);
    }

    // What the light dialogs do to the working copy: change a light in place, remove one and add one.
    private static void Edit(WadStatic working)
    {
        working.Lights[0].Intensity = 0.9f;
        working.Lights[0].Position = new Vector3(7.0f, 8.0f, 9.0f);
        working.Lights.RemoveAt(1);
        working.Lights.Add(new WadLight(Vector3.One, 1.0f, 1.0f));
    }

    private static void AssertUntouched(WadStatic original)
    {
        Assert.AreEqual(2, original.Lights.Count);
        Assert.AreEqual(0.5f, original.Lights[0].Intensity);
        Assert.AreEqual(4.0f, original.Lights[0].Radius);
        Assert.AreEqual(new Vector3(1.0f, 2.0f, 3.0f), original.Lights[0].Position);
        Assert.AreEqual(0.25f, original.Lights[1].Intensity);
    }
}
