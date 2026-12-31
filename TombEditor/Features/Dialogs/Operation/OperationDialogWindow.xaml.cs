#nullable enable

using Nickelony.Toolkit.Windowing;
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.Operation;

public partial class OperationDialogWindow : DialogView
{
    // Taskbar progress is a View concern: the VM only exposes Progress/State and this window
    // mirrors them onto the owning window's taskbar button.
    private IntPtr _taskbarHwnd = IntPtr.Zero;
    private Window? _taskbarWindow;

    // The native fallback for an owner that is not a WPF window, and the fraction it shows last.
    private TaskbarProgressHandle? _taskbarProgress;
    private double _taskbarFraction;

    public OperationDialogWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    /// <summary>The log is selectable and copyable: Ctrl+C copies the selected lines (all when none are selected).</summary>
    private void LogList_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.C || !System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control))
            return;

        var lines = logList.SelectedItems.Count > 0
            ? logList.SelectedItems.OfType<OperationDialogWindowViewModel.LogEntry>()
            : logList.Items.OfType<OperationDialogWindowViewModel.LogEntry>();

        var text = string.Join(Environment.NewLine, lines.Select(line => line.Text));
        if (text.Length > 0)
            ClipboardText.TrySetText(text);

        e.Handled = true;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is OperationDialogWindowViewModel vm && HostWindow is { } host)
        {
            var interop = new WindowInteropHelper(host);
            vm.SetWindowHandle(interop.Handle);

            // The dialog is hidden from the taskbar, so build/open progress must be shown on the
            // owning (main) window's taskbar button instead of this dialog's own handle.
            _taskbarHwnd = interop.Owner != IntPtr.Zero ? interop.Owner : interop.Handle;
            _taskbarWindow = FindWindowByHandle(_taskbarHwnd);

            // Prefer WPF taskbar support, with the native owner handle as a fallback.
            if (_taskbarWindow is not null && _taskbarWindow.TaskbarItemInfo is null)
                _taskbarWindow.TaskbarItemInfo = new TaskbarItemInfo();
            else if (_taskbarWindow is null && _taskbarHwnd != IntPtr.Zero)
                _taskbarProgress = TaskbarProgressHandle.Create(new NativeWindow(_taskbarHwnd, NativeWindowKind.Win32));

            vm.PropertyChanged += OnVmPropertyChanged;

            // Put an (empty) progress bar on the taskbar right away.
            if (vm.IsProgressVisible)
                SetTaskbarState(TaskbarItemProgressState.Normal);

            vm.Start();
        }
    }

    // Always clear the taskbar progress once the dialog goes away.
    private void OnClosed(object? sender, EventArgs e)
    {
        SetTaskbarState(TaskbarItemProgressState.None);
        _taskbarProgress?.Dispose();
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not OperationDialogWindowViewModel vm)
            return;

        switch (e.PropertyName)
        {
            // Mirror live progress onto the taskbar. Stop once the operation has ended so the
            // red error bar keeps its last value (the VM resets Progress to 0 on failure).
            case nameof(OperationDialogWindowViewModel.Progress) when vm.State == OperationState.Running:
                SetTaskbarValue(vm.Progress);
                break;

            // Error bar on failure, cleared otherwise; flash the taskbar button so a completed
            // build/load is noticed while the app is in the background.
            case nameof(OperationDialogWindowViewModel.State) when vm.State != OperationState.Running:
                SetTaskbarState(vm.State == OperationState.Failed
                    ? TaskbarItemProgressState.Error
                    : TaskbarItemProgressState.None);
                RequestAttention();
                break;

            // Focus OK as soon as the operation reports success.
            case nameof(OperationDialogWindowViewModel.IsOkEnabled) when vm.IsOkEnabled:
                okButton.Focus();
                break;
        }
    }

    private static Window? FindWindowByHandle(IntPtr hwnd)
    {
        if (Application.Current is { } app)
        {
            foreach (Window window in app.Windows)
            {
                if (new WindowInteropHelper(window).Handle == hwnd)
                    return window;
            }
        }

        return null;
    }

    // Flashes the owning window's taskbar button until that window comes to the front, unless
    // a window of the application is in front already.
    private void RequestAttention()
    {
        if (_taskbarHwnd == IntPtr.Zero || Application.Current?.Windows.OfType<Window>().Any(window => window.IsActive) == true)
            return;

        var attention = WindowAttentionHandle.Request(new NativeWindow(_taskbarHwnd, NativeWindowKind.Win32));

        // The flash outlives this dialog, which may close by itself when the operation is done, so the
        // request is taken back when the owner is activated; without a WPF owner the flash stops by itself.
        if (_taskbarWindow is not { } owner)
            return;

        void OnOwnerActivated(object? sender, EventArgs e)
        {
            owner.Activated -= OnOwnerActivated;
            attention.Dispose();
        }

        owner.Activated += OnOwnerActivated;
    }

    private void SetTaskbarState(TaskbarItemProgressState state)
    {
        if (_taskbarWindow?.TaskbarItemInfo is { } taskbar)
        {
            taskbar.ProgressState = state;
        }
        else if (_taskbarProgress is not null)
        {
            _taskbarProgress.Set(state switch
            {
                TaskbarItemProgressState.Normal => TaskbarProgressState.Normal,
                TaskbarItemProgressState.Error => TaskbarProgressState.Error,
                _ => TaskbarProgressState.None,
            }, _taskbarFraction);
        }
    }

    private void SetTaskbarValue(int progress)
    {
        if (_taskbarWindow?.TaskbarItemInfo is { } taskbar)
        {
            // The shell switches to determinate mode implicitly on SetProgressValue, but
            // TaskbarItemInfo does not - make sure a state is set for operations created with
            // noProgressBar that still report numeric progress.
            if (taskbar.ProgressState == TaskbarItemProgressState.None)
                taskbar.ProgressState = TaskbarItemProgressState.Normal;

            taskbar.ProgressValue = progress / 100.0;
        }
        else if (_taskbarProgress is not null)
        {
            _taskbarFraction = progress / 100.0;
            _taskbarProgress.Set(TaskbarProgressState.Normal, _taskbarFraction);
        }
    }
}
