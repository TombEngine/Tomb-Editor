#nullable enable

using SoundTool.ViewModels;
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using TombLib.Utils;
using TombLib.Wad;

namespace SoundTool;

/// <summary>WPF shell responsible only for window lifecycle and native message routing.</summary>
public partial class MainWindow : Window
{
    private readonly Configuration _configuration;
    private readonly MainViewModel _viewModel;
    private bool _closeConfirmed;

    public MainWindow(Configuration configuration, MainViewModel viewModel)
    {
        _configuration = configuration;
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;

        // Like the WinForms list, sounds are shown sorted by id.
        SoundList.Items.SortDescriptions.Add(new SortDescription(nameof(SoundInfoViewModel.Id), ListSortDirection.Ascending));
        SoundList.Columns[0].SortDirection = ListSortDirection.Ascending;

        RestorePlacement();
        Closing += WindowClosing;
        SourceInitialized += (_, _) => HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WindowMessage);
        viewModel.PropertyChanged += (_, e) => {
            if (e.PropertyName == nameof(MainViewModel.SelectedSound) && viewModel.SelectedSound is not null)
                SoundList.ScrollIntoView(viewModel.SelectedSound);
        };
    }

    // Copy and paste of sound infos work window-wide, except while a text input has the focus.
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        if (e.Handled || Keyboard.Modifiers != ModifierKeys.Control || Keyboard.FocusedElement is TextBoxBase or PasswordBox)
            return;

        var command = e.Key switch
        {
            Key.C => _viewModel.CopyCommand,
            Key.V => _viewModel.PasteCommand,
            _ => null
        };

        if (command is null)
            return;

        command.Execute(null);
        e.Handled = true;
    }

    private void SoundsSelectionChanged(object sender, SelectionChangedEventArgs e) =>
        _viewModel.SelectedSounds = [.. ((DataGrid)sender).SelectedItems.OfType<SoundInfoViewModel>()];

    private void SamplesSelectionChanged(object sender, SelectionChangedEventArgs e) =>
        _viewModel.SelectedSamples = [.. ((DataGrid)sender).SelectedItems.OfType<SampleViewModel>()];

    private void RecentMenuSubmenuOpened(object sender, RoutedEventArgs e)
    {
        for (int i = RecentMenu.Items.IndexOf(RecentSeparator) - 1; i >= 0; i--)
            RecentMenu.Items.RemoveAt(i);

        for (int i = 0; i < _viewModel.RecentFiles.Count; i++)
        {
            var file = _viewModel.RecentFiles[i];
            RecentMenu.Items.Insert(i, new MenuItem { Header = new TextBlock { Text = file }, Command = _viewModel.OpenCommand, CommandParameter = file });
        }
    }

    private void SoundListDoubleClick(object sender, MouseButtonEventArgs e) => _viewModel.PlayCommand.Execute(null);

    /// <summary>
    /// Asks to save unsaved changes before an update closes SoundTool.
    /// </summary>
    /// <returns><see langword="false"/> when the user keeps SoundTool open.</returns>
    public bool ConfirmCloseForUpdate()
        => _viewModel.CanClose();

    /// <summary>
    /// Closes the window for an update after <see cref="ConfirmCloseForUpdate"/>, without asking again.
    /// </summary>
    public void CloseForUpdate()
    {
        _closeConfirmed = true;
        Close();
    }

    private void WindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_closeConfirmed && !_viewModel.CanClose())
        {
            e.Cancel = true;
            return;
        }

        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        _configuration.Window_FormMain_Position = new System.Drawing.Point((int)bounds.Left, (int)bounds.Top);
        _configuration.Window_FormMain_Size = new System.Drawing.Size((int)bounds.Width, (int)bounds.Height);
        _configuration.Window_FormMain_Maximized = WindowState == WindowState.Maximized;
        _configuration.SaveTry();
        WadSoundPlayer.StopSample();
    }

    private void RestorePlacement()
    {
        var size = _configuration.Window_FormMain_Size;
        Width = Math.Max(MinWidth, size.Width);
        Height = Math.Max(MinHeight, size.Height);
        var position = _configuration.Window_FormMain_Position;
        if (position.X >= 0 && position.Y >= 0)
        {
            var bounds = new Rect(position.X, position.Y, Width, Height);
            var desktop = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (desktop.IntersectsWith(bounds))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = position.X;
                Top = position.Y;
            }
        }

        if (_configuration.Window_FormMain_Maximized)
            WindowState = WindowState.Maximized;
    }

    private IntPtr WindowMessage(IntPtr handle, int messageId, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (messageId != SingleInstanceManagement.WM_COPYDATA && messageId != SingleInstanceManagement.WM_SHOWWINDOW)
            return IntPtr.Zero;

        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;

        Activate();
        if (messageId == SingleInstanceManagement.WM_COPYDATA)
        {
            var filename = SingleInstanceManagement.Catch(messageId, lParam);
            if (filename is not null)
                Dispatcher.BeginInvoke(new Action(() => _viewModel.Open(filename)));
        }

        handled = true;
        return IntPtr.Zero;
    }
}
