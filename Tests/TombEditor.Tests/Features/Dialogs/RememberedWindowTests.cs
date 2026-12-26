using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using TestSupport;
using TombEditor.Features.DockableViews.TexturePanel;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.LevelData;
using TombLib.Theming.Wpf;
using TombLib.WPF.Dialogs;

namespace TombEditor.Tests.Features.Dialogs;

/// <summary>A window that keeps its place opens where the user left it and keeps the place under its own name, and the others keep none.</summary>
[TestClass]
[DoNotParallelize]
public sealed class RememberedWindowTests
{
    // The windows that keep no place, although they are opened here.
    private static readonly string[] s_withoutPlace = ["ResizeRoomWindow", "SelectRoomByTagsWindow", "CameraWindow", "SinkWindow", "SoundSourceWindow", "PortalWindow"];

    // The windows whose size, or height, follows their content.
    private static readonly string[] s_sizedByContent = ["TriggerWindow", "TransformWindow", "MoveableWindow", "StaticWindow", "FlybyCameraWindow", "ReplaceObjectWindow"];

    [TestMethod]
    public void AWindowOpensWhereItWasLeft_AndKeepsThePlaceUnderItsName() => StaUiThread.Run(static () =>
    {
        using AppThemeService themes = ThemingTestHost.Create();
        using var rig = SurfaceRig.Create(configure: services => services.AddSingleton(themes));
        using var windows = new CommandWindows(rig);
        var faults = new List<string>();

        foreach ((string command, TRVersion.Game version, Func<FixtureHandles, ObjectInstance?> getObject) in WindowReactionTests.s_modalWindows)
            CheckModal(() => windows.Run(command), version, getObject, command);

        CheckModal(() => ((TexturePanelViewModel)rig.Window.texturePanelView.DataContext).BumpMapsCommand.Execute(null), TRVersion.Game.TR4, static _ => null, "the texture panel");
        CheckModal(() => ((TexturePanelViewModel)rig.Window.texturePanelView.DataContext).TextureSoundsCommand.Execute(null), TRVersion.Game.TR4, static _ => null, "the texture panel");

        foreach ((string command, Func<FixtureHandles, ObjectInstance?> getObject) in WindowReactionTests.s_tools)
        {
            Prepare(TRVersion.Game.TombEngine, getObject);
            Check(use =>
            {
                DialogView view = windows.Open(command);

                use(view);
                CommandWindows.Close(view);
                SurfaceRig.Pump();
            });
        }

        Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, faults));

        void CheckModal(Action open, TRVersion.Game version, Func<FixtureHandles, ObjectInstance?> getObject, string source)
        {
            Prepare(version, getObject);
            Check(use => CommandWindows.During(open, source, use));
        }

        void Prepare(TRVersion.Game version, Func<FixtureHandles, ObjectInstance?> getObject)
        {
            (Level level, FixtureHandles handles) = FixtureLevel.CreateLevel(version);
            rig.Workspace.Open(level);
            rig.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(4, 4) });
            rig.Workspace.Selection.SelectObject(getObject(handles));
            SurfaceRig.Pump();
        }

        void Check(Action<Action<DialogView>> show)
        {
            string name = string.Empty;
            string? opened = null;

            // Every window has a place of its own, which tells the name that the window asks for.
            Dictionary<string, WindowPlacement> before = UiStateSettings.WindowPlacements.Default.Keys.Append("Options").Order(StringComparer.Ordinal)
                .Select(static (key, index) => (key, place: new WindowPlacement(20 + index * 5, 30 + index * 3, 1010, 640, false)))
                .ToDictionary(static entry => entry.key, static entry => entry.place);

            _ = rig.Workspace.Settings.SetAsync(UiStateSettings.WindowPlacements, before).Result;

            show(view =>
            {
                var window = Window.GetWindow(view);

                name = view.GetType().Name;
                opened = before.FirstOrDefault(entry => window.Left - windows.Owner.Left == entry.Value.X && window.Top - windows.Owner.Top == entry.Value.Y).Key;
            });

            string? expected = s_withoutPlace.Contains(name) ? null : name[..^"Window".Length];

            if (opened != expected)
                faults.Add($"{name} opens at the place of \"{opened}\".");

            IEnumerable<string> moved = rig.Workspace.Settings.Get(UiStateSettings.WindowPlacements)
                .Where(entry => (s_sizedByContent.Contains(name) ? entry.Value with { Width = 1010, Height = 640 } : entry.Value) != before.GetValueOrDefault(entry.Key))
                .Select(static entry => $"{entry.Key} {entry.Value}");

            foreach (string place in moved)
                faults.Add($"{name} changes the place of {place}.");
        }
    });
}
