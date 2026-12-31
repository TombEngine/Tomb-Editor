using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using System.Runtime.InteropServices;
using TestSupport;
using TombEditor.Navigation;
using TombEditor.Rooms;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Surfaces;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Settings;
using TombLib.WPF.Controls.Rendering;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>A 3D view that a test uses with the mouse, as Windows sends its messages.</summary>
internal static class ViewportStage
{
    public const uint KillFocus = 0x0008;
    public const uint MouseMove = 0x0200;
    public const uint LeftDown = 0x0201;
    public const uint LeftUp = 0x0202;
    public const uint LeftDoubleClick = 0x0203;
    public const uint RightDown = 0x0204;
    public const uint RightUp = 0x0205;
    private const int CaptureChanged = 0x0215;

    /// <summary>Gets what was running when the view of the running test lost the capture of the mouse, for the message of a test that fails.</summary>
    public static string CaptureLoss { get; private set; } = string.Empty;

    /// <summary>Runs a test in a view that is shown, over an empty room that is seen from above, with no key held and nothing selected in the room.</summary>
    /// <param name="test">The test.</param>
    public static void WithView(Action<Workspace, LevelPanel, PostedKeys> test)
        => WithView(null, (rig, panel, keys) => test(rig.Workspace, panel, keys));

    /// <summary>Runs a test as <see cref="WithView(Action{Workspace, LevelPanel, PostedKeys})"/> does, with services of its own.</summary>
    /// <param name="configure">Adds the services of the test, or <see langword="null"/>.</param>
    /// <param name="test">The test.</param>
    /// <param name="editObject">Opens the window of an object, or <see langword="null"/> for nothing.</param>
    public static void WithView(Action<IServiceCollection>? configure, Action<SurfaceRig, LevelPanel, PostedKeys> test, Action<ObjectInstance, IWindowOwner?>? editObject = null) => StaUiThread.Run(() =>
    {
        using var rig = SurfaceRig.Create(configure: configure);
        using LevelPanel panel = ViewportRig.CreatePanel(rig, editObject);
        using IDisposable window = ViewportRig.Show(panel);
        using var keys = new PostedKeys();

        // What the new window still has to do would otherwise be done in the middle of a press, as soon as the program waits for another thread there.
        ShownView.Pump();
        CaptureLoss = string.Empty;
        panel.MessageHook += NoteCaptureLoss;

        Room room = rig.Handles.Hall;

        keys.Hold();

        foreach (SettingDescriptor<bool> animation in new[] { ViewportSettings.AnimateCameraOnReset, ViewportSettings.AnimateCameraOnRelocation })
            rig.Workspace.Settings.SetAsync(animation, false).Wait();

        rig.Workspace.Get<RoomNavigation>().SelectRoom(room);
        rig.Workspace.Modes.SwitchMode(EditorMode.Geometry);
        rig.Workspace.Modes.SelectTool(new EditorTool { Tool = EditorToolType.Selection });
        rig.Workspace.Picks.SelectTexture(new TextureArea { Texture = rig.Handles.Texture, TexCoord1 = new(16, 0), TexCoord2 = new(16, 16), TexCoord3 = new(0, 16) });
        rig.Workspace.Selection.SelectObject(null);
        rig.Workspace.Selection.SelectSectors(SectorSelection.None);
        panel.ShowMoveables = panel.ShowStatics = panel.ShowVolumes = panel.ShowGhostBlocks = panel.ShowImportedGeometry = false;

        foreach (PositionBasedObjectInstance instance in room.Objects.ToArray())
            room.RemoveObject(rig.Workspace.Level, instance);

        panel.Camera = new ArcBallCamera(room.WorldPos + room.GetLocalCenter() with { Y = 0.0f }, 1.35f, 0.0f, -1.57f, 1.57f, 16384.0f, 10.0f, 1000000.0f, 1.0f);
        panel.UpdateDisplayedCamera();
        panel.CollectVisibleRooms();

        // A pointer is over the view before it presses a button there, and the view does something when it comes in.
        Send(panel, MouseMove, 0, At(panel, room, 2, 2));
        test(rig, panel, keys);
    });

    /// <summary>Gets the pixel of the view over a sector on the height of the room itself, as a message of the mouse has it.</summary>
    public static nint At(LevelPanel panel, Room room, int x, int z)
        => At(panel, room.WorldPos + new Vector3((x + 0.4f) * Level.SectorSizeUnit, 0.0f, (z + 0.4f) * Level.SectorSizeUnit));

    /// <summary>Gets the pixel of the view over a place of the level, as a message of the mouse has it.</summary>
    public static nint At(LevelPanel panel, Vector3 point)
    {
        var size = panel.ClientSize;
        Vector4 clip = Vector4.Transform(new Vector4(point, 1.0f), panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));

        return ((nint)((0.5f - clip.Y / clip.W * 0.5f) * size.Height) << 16) | (nint)((0.5f + clip.X / clip.W * 0.5f) * size.Width);
    }

    /// <summary>Gets the place in the level of the tip of the red arrow of the gizmo, in the view as it was drawn last.</summary>
    /// <param name="workspace">The workspace, with the size of the gizmo.</param>
    /// <param name="panel">The view.</param>
    /// <param name="position">The place of the gizmo.</param>
    /// <returns>The place.</returns>
    public static Vector3 GetArrowTip(Workspace workspace, LevelPanel panel, Vector3 position)
    {
        float length = workspace.Settings.Get(GizmoSettings.Size) * 1.13f;

        if (!workspace.Settings.Get(GizmoSettings.HasFixedSize))
        {
            var size = panel.ClientSize;
            var view = new GizmoView(panel.Camera.GetViewProjectionMatrix(size.Width, size.Height), panel.Camera.GetPosition(), new Vector2(size.Width, size.Height), RenderingDpi.GetScale(panel));

            length *= view.GetLength(position);
        }

        return position + (Vector3.UnitX * length);
    }

    /// <summary>Sends a message of the mouse to the view, which has done its work when this returns.</summary>
    public static void Send(LevelPanel panel, uint message, nint buttons, nint position)
        => _ = SendMessage(panel.Handle, message, buttons, position);

    private static nint NoteCaptureLoss(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == CaptureChanged)
            CaptureLoss += $"\nThe capture went to the window {lParam:x}:\n{Environment.StackTrace}";

        return 0;
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint buttons, nint position);
}
