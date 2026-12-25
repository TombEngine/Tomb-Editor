#nullable enable

using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Windowing;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Services;
using WadTool.Controls;
using WadTool.Features.Dialogs.ResizeModel;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.ResizeModel;

/// <summary>The preview of the resize in the 3D view of the main window.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ResizeModelPreviewTests
{
    private static readonly WadMoveableId Id = new(WadFixture.RichMoveableId);

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EveryChangeIsPreviewedAsTheResizeWouldMakeIt_AndTheWadStaysAsItIs(bool isResizedAlready)
    {
        Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));

        var wad = WadFixture.Create();
        var moveable = wad.Moveables[Id];
        moveable.Bones[0].Mesh.VertexPositions[0] = new Vector3(1000, 0, 0);

        if (isResizedAlready)
            wad.Moveables[Id] = moveable = (WadMoveable)WadModelResize.Resize(wad, moveable, new Vector3(1.25f, 1.5f, 0.75f), true)!;

        string before = WadTextDump.Dump(wad);
        var preview = new RecordingPreview();
        var window = new ResizeModelWindowViewModel(wad, moveable, static (_, _) => { }, new LocalizationService(), preview);
        Assert.AreEqual(0, preview.Shown.Count, "The view shows this size already.");

        window.KeepProportions = false;
        window.Y = 2.0;
        window.X = 0.5;
        Assert.AreEqual(2, preview.Shown.Count);

        var expected = (WadMoveable)WadModelResize.Resize(wad, moveable, new Vector3(0.5f, 2, isResizedAlready ? 0.75f : 1.0f), true, true)!;
        var actual = (WadMoveable)preview.Shown[^1]!;

        for (int i = 0; i < expected.Bones.Count; i++)
        {
            Assert.AreEqual(expected.Bones[i].Translation, actual.Bones[i].Translation);
            CollectionAssert.AreEqual(expected.Bones[i].Mesh.ToByteArray(), actual.Bones[i].Mesh.ToByteArray());
        }

        CollectionAssert.AreEqual(expected.Skin!.ToByteArray(), actual.Skin!.ToByteArray());
        Assert.AreEqual(expected.Animations[0].KeyFrames[0].Offset, actual.Animations[0].KeyFrames[0].Offset);
        CollectionAssert.AreEqual(expected.Animations[0].KeyFrames[0].Angles, actual.Animations[0].KeyFrames[0].Angles);

        window.X = 128.0;
        Assert.AreNotEqual(string.Empty, window.Problem);
        Assert.IsNull(preview.Shown[^1], "Factors that do not fit keep the last picture.");

        window.ResetCommand.Execute(null);
        Assert.AreEqual(string.Empty, window.Problem);
        Assert.AreEqual(isResizedAlready, moveable != preview.Shown[^1]);
        Assert.AreEqual(new Vector3(1000, 0, 0), ((WadMoveable)preview.Shown[^1]!).Bones[0].Mesh.VertexPositions[0], "1 is the original size.");
        Assert.AreEqual(before, WadTextDump.Dump(wad));

        // A position of a key frame that gets too large is told only by the resize; the picture stays.
        moveable.Animations[0].KeyFrames[0].Offset = new Vector3(0, 30000, 0);
        Assert.IsNull(WadModelResize.TryCreatePreview(wad, moveable, new Vector3(3)));
    }

    [DataTestMethod]
    [DataRow("Resize")]
    [DataRow("Cancel")]
    [DataRow("Escape")]
    [DataRow("Close")]
    public void TheMainWindowShowsTheSizeWhileTheWindowIsOpen(string wayOut)
        => StaUiThread.Run(() =>
        {
            Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));

            using var host = new WadToolTestHost(realDialogs: true);
            using var located = new LocatedServices(host.Provider);
            host.Wads.Destination = WadFixture.Create();
            var wad = host.Wads.Destination;
            var main = host.Provider.GetRequiredService<MainWindow>();
            var panel = (PanelRenderingMainPreview)((Border)main.FindName("panel3DHost")).Child;
            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = Id };
            host.Wads.MarkSaved();

            var moveable = wad.Moveables[Id];
            var camera = panel.Camera;
            string before = WadTextDump.Dump(wad);
            List<IWadObject?> pictures = [];

            using var answer = new DialogAnswer<ResizeModelWindowViewModel>(dialog =>
            {
                var window = Application.Current.Windows.OfType<Window>().Single(window => (window.Content as FrameworkElement)?.DataContext == dialog || window.DataContext == dialog);

                foreach (double factor in new[] { 1.5, 2.0 })
                {
                    InputWindow.Find<NumericUpDown>(window).First().Value = factor;
                    InputWindow.Flush();
                    Assert.AreEqual(moveable.Bones[1].Translation * (float)factor, ((WadMoveable)panel.CurrentObject!).Bones[1].Translation);
                }

                Assert.AreEqual(before, WadTextDump.Dump(wad));
                Assert.IsFalse(host.History.CanUndo);
                Assert.IsFalse(host.Wads.HasUnsavedChanges);

                switch (wayOut)
                {
                    case "Resize":
                        dialog.ConfirmCommand.Execute(null);
                        break;

                    case "Cancel":
                        dialog.CancelCommand.Execute(null);
                        break;

                    case "Escape":
                        _ = InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, Environment.TickCount, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
                        break;

                    default:
                        window.Close();
                        break;
                }

                pictures.Add(panel.CurrentObject);
            });

            host.Provider.GetRequiredService<IWadToolDialogs>().ResizeModel();
            Assert.IsTrue(answer.WasAsked);
            InputWindow.Flush();

            Assert.AreSame(wad.Moveables[Id], panel.CurrentObject);
            Assert.AreSame(camera, panel.Camera, "The camera stays, also after the resize.");
            Assert.AreEqual(wayOut == "Resize", host.Wads.HasUnsavedChanges);
            Assert.AreEqual(wayOut == "Resize", host.History.CanUndo);

            if (wayOut == "Resize")
            {
                Assert.AreEqual(moveable.Bones[1].Translation * 2.0f, wad.Moveables[Id].Bones[1].Translation);
                Assert.AreNotSame(moveable, pictures.Single(), "The old size does not show between the preview and the resized object.");
            }
            else
            {
                Assert.AreSame(moveable, panel.CurrentObject);
                Assert.AreEqual(before, WadTextDump.Dump(wad));
            }
        });

    private sealed class RecordingPreview : IObjectPreview
    {
        public List<IWadObject?> Shown { get; } = [];

        public void Show(Func<IWadObject?> create) => Shown.Add(create());

        public void End() { }

        public WindowBounds? GetScreenBounds() => null;
    }
}
