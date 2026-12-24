using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Reflection;
using TestSupport;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Services;

namespace WadTool.Tests.Infrastructure;

/// <summary>Runs a test on the window of the animation editor, which edits a moveable with three animations. Its 3D view draws nothing.</summary>
internal static class AnimationEditorInWindow
{
    /// <summary>Opens the window, runs a test and closes the window.</summary>
    /// <param name="body">The test, with the view model, the view and the window that shows it.</param>
    /// <param name="gameVersion">The engine of the wad. Only Tomb Engine has the panels of the blending and the root motion.</param>
    public static void Run(Action<AnimationEditorWindowViewModel, AnimationEditorWindow, InputWindow> body, TRVersion.Game gameVersion = TRVersion.Game.TR4)
        => StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var host = new WadToolTestHost(realDialogs: true);
            using var services = new LocatedServices(host.Provider);
            Wad2 wad = WadFixture.Create();
            wad.GameVersion = gameVersion;
            host.Wads.Destination = wad;
            using var session = host.OpenEditor(new WadMoveableId(35));
            var editor = new AnimationEditorWindowViewModel(session, host.Session.Configuration, host.Provider.GetRequiredService<IReferenceLevelService>(), host.Provider.GetRequiredService<IMessenger>());
            var view = new AnimationEditorWindow();

            // A design time view has no model to pose.
            object panel = typeof(AnimationEditorWindow).GetField("_panel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
            GiveModel((PanelRenderingAnimationEditor)panel, editor);
            view.DataContext = editor;

            using var window = new InputWindow(view, 1250.0, 900.0);

            body(editor, view, window);
        }));

    /// <summary>Gives a 3D view that draws nothing the model whose pose the editor changes.</summary>
    /// <param name="panel">The 3D view.</param>
    /// <param name="editor">The view model.</param>
    public static void GiveModel(PanelRenderingAnimationEditor panel, AnimationEditorWindowViewModel editor)
        => typeof(PanelRenderingAnimationEditor).GetField("_model", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(panel, new AnimationPose(editor.Editor.Moveable));

    /// <summary>Selects an animation, as a click in the list does.</summary>
    /// <param name="editor">The view model.</param>
    /// <param name="index">The index of the animation.</param>
    public static void Select(this AnimationEditorWindowViewModel editor, int index)
        => editor.AnimationList.SelectedAnim = editor.AnimationList.Animations.Single(item => item.Node.Index == index);

    /// <summary>Describes all animations as a save would write them.</summary>
    /// <param name="editor">The editor.</param>
    /// <returns>A text that differs when anything of the animations does.</returns>
    public static string Describe(this global::WadTool.AnimationEditor editor)
        => string.Join(Environment.NewLine, editor.Animations.Select(node => node.Index + " " + WadTextDump.DumpAnimation(editor.GetSavedAnimation(node))));
}
