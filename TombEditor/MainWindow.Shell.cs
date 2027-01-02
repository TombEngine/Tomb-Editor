#nullable enable

using AvalonDock;
using CommunityToolkit.Mvvm.Messaging;
using DarkUI.WPF.AvalonDock;
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using TombEditor.LevelFiles;
using TombEditor.Sessions;
using TombEditor.Shell;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Input;

namespace TombEditor;

/// <summary>Window shell behavior: file drops, second-instance messages, activation, and the requests of the editor to the main window.</summary>
internal partial class MainWindow
{
    private const int WmClipboardUpdate = 0x031D;
    private const int WmSysCommand = 0x0112;
    private const int ScClose = 0xF060;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr hwnd);

    private void InitializeShell()
    {
        AllowDrop = true;
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle)?.AddHook(WindowMessage);
            AddClipboardFormatListener(handle);
        };

        // A view or a tool panel that was popped out has a window of its own, by which the user can come back to the program too.
        foreach (DockingManager manager in new[] { dockManager, editorDockManager })
            _ = DockFloatingWindows.Observe(manager, window => window.Activated += (_, _) => AnnounceActivation());
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        AnnounceActivation();
    }

    private void AnnounceActivation()
        => _messenger.SendThroughSession(new ShellActivatedMessage(), _sessions.Current);

    protected override void OnDragOver(System.Windows.DragEventArgs e)
    {
        base.OnDragOver(e);
        e.Effects = DroppedFiles.AreSupported(e.ToPointerDragEventArgs()) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    protected override void OnDrop(System.Windows.DragEventArgs e)
    {
        base.OnDrop(e);
        _droppedFiles.Open(e.ToPointerDragEventArgs(), this.GetWin32Window());
        e.Handled = true;
    }

    private IntPtr WindowMessage(IntPtr handle, int messageId, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (messageId == WmClipboardUpdate)
        {
            _commands.NotifyClipboardChanged();
            return IntPtr.Zero;
        }

        // Alt+F4, Close window of the taskbar and the Close of UI Automation send the Close of the window menu. The window closes itself, as its Close button does, rather than
        // leave it to the default procedure of the window, which ignored it once the command palette had been open. A window that a modal dialog has disabled is left to that procedure.
        if (messageId == WmSysCommand && ((long)wParam & 0xFFF0) == ScClose && IsWindowEnabled(handle))
        {
            handled = true;
            Close();
            return IntPtr.Zero;
        }

        if (messageId != SingleInstanceManagement.WM_COPYDATA && messageId != SingleInstanceManagement.WM_SHOWWINDOW)
            return IntPtr.Zero;

        handled = true;

        if (messageId == SingleInstanceManagement.WM_COPYDATA)
        {
            var fileName = SingleInstanceManagement.Catch(messageId, lParam);
            if (fileName is not null
                && (fileName.EndsWith(".prj2", StringComparison.InvariantCultureIgnoreCase) || fileName.EndsWith(".prj", StringComparison.InvariantCultureIgnoreCase)))
            {
                RestoreWindowState();
                Dispatcher.BeginInvoke(new Action(() => OpenLevelFromOtherInstance(fileName)));
            }
        }
        else
        {
            RestoreWindowState();
        }

        return IntPtr.Zero;
    }

    private void OpenLevelFromOtherInstance(string fileName)
    {
        if (_document.Value.Level.Settings.LevelFilePath == fileName)
            return;

        // Open the file only while the main window is the only window, otherwise close the others first.
        foreach (Window window in Application.Current.Windows)
        {
            if (!ReferenceEquals(window, this) && window.IsLoaded)
                window.Close();
        }

        // A level of the original editor is imported, as at startup.
        if (fileName.EndsWith(".prj", StringComparison.InvariantCultureIgnoreCase))
            _levelFiles.Import(this.GetWin32Window(), fileName);
        else
            _levelFiles.Open(this.GetWin32Window(), fileName);
    }

    private void RestoreWindowState()
    {
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;

        Activate();
    }

    bool IShellCommands.Quit()
        => this.TryClose();

    void IShellCommands.ToggleToolWindow(string name)
    {
        if (name == "ToolPalette")
            ToggleToolPalette();
        else
            ToggleAnchorable(ContentIdForPanelName(name));

        // The check marks of the Window menu read the panels.
        _commands.NotifyPanelsChanged();
    }

    void IShellCommands.SwitchLayout(int layoutIndex)
        => SwitchLayout(layoutIndex);

    void IShellCommands.ActivateDefaultControl(string containerName)
        => ActivateSearch(containerName);

    void IShellCommands.ShowCommandPalette()
        => _commands.ShowPalette();

    // The 3D view is not drawn while its geometry is rebuilt (SmartBuildGeometry while geometry is dragged, and the undo of geometry): it would draw half-rebuilt geometry,
    // which shows as the view breaking into horizontal stripes.
    void IShellCommands.SuspendRendering()
        => _panel3D.AllowRendering = false;

    void IShellCommands.ResumeRendering()
        => _panel3D.AllowRendering = true;

    void IShellCommands.ShowTexture(TextureArea texture)
        => texturePanelView.ShowTexture(texture);

    void IShellCommands.ResetPalette()
        => paletteView.ResetPalette();

    // Arranges the panels as a saved layout, or the default one for -1, and has the check marks of the Window menu read the panels again.
    private void SwitchLayout(int layoutIndex)
    {
        ApplyLayoutByIndex(layoutIndex);
        _commands.NotifyPanelsChanged();
    }
}
