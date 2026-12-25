#nullable enable

using DarkUI.WPF.Extensions;
using SoundTool.Commands;
using SoundTool.Settings;
using SoundTool.ViewModels;
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Input;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.Workbench.Wpf.Commands;

namespace SoundTool;

/// <summary>WPF shell responsible only for window lifecycle and native message routing.</summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private bool _closeConfirmed;

    public MainWindow(
        ISoundToolSettingsStore settings,
        MainViewModel viewModel,
        HostCommands commands,
        HostCommandTitles titles,
        ShortcutTexts shortcuts,
        AgentSwitchViewModel agentSwitch,
        AgentStatusViewModel agentStatus)
    {
        _viewModel = viewModel;
        Commands = commands;
        Titles = titles;
        Shortcuts = shortcuts;
        AgentSwitch = agentSwitch;
        AgentStatus = agentStatus;
        InitializeComponent();
        DataContext = viewModel;

        // Like the WinForms list, sounds are shown sorted by id.
        SoundList.Items.SortDescriptions.Add(new SortDescription(nameof(SoundInfoViewModel.Id), ListSortDirection.Ascending));
        SoundList.Columns[0].SortDirection = ListSortDirection.Ascending;
        viewModel.GetShownSounds = () => SoundList.Items.OfType<SoundInfoViewModel>();

        viewModel.ApplySearch = SearchField.ApplySearchText;
        viewModel.CommitInput = TypedNumber.Commit;
        TypedNumber.CommitWithoutKeyboard(this);

        Closing += WindowClosing;
        WindowConfiguration.ConfigureWindow(this, new SettingsWindowPlacementStore(settings), "Main");

        // The last chance for a change whose write failed: the place of a minimized window is not kept, so its closing need not write anything.
        Closed += (_, _) => settings.Flush();

        // A move of the keyboard focus ends the run of edits that merge into one undo step.
        PreviewGotKeyboardFocus += (_, _) => _viewModel.EndEditRun();

        SourceInitialized += (_, _) => HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WindowMessage);
        viewModel.ShownSounds.Filtered += SelectOtherSoundsAgain;
        viewModel.ShownSounds.PropertyChanged += (_, _) =>
        {
            if (viewModel.ShownSounds.SelectedItem is { } sound)
                SoundList.ScrollIntoView(sound);
        };
    }

    /// <summary>Gets the commands of the command host, which the menus and the buttons bind to as <c>Commands[file.save]</c>.</summary>
    public HostCommands Commands { get; }

    /// <summary>Gets the titles that the commands have now, which the menus show as <c>Titles[edit.undo]</c>.</summary>
    public HostCommandTitles Titles { get; }

    /// <summary>Gets the shortcuts that the commands have now, which the menus show as <c>Shortcuts[file.save]</c>.</summary>
    public ShortcutTexts Shortcuts { get; }

    /// <summary>Gets the master switch of the agents of SoundTool for the Tools menu.</summary>
    public AgentSwitchViewModel AgentSwitch { get; }

    /// <summary>Gets the indicator that shows a connected agent and stops it.</summary>
    public AgentStatusViewModel AgentStatus { get; }

    // A row that the search hides leaves the selection of the grid, but not the one of the user.
    private void SoundsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_viewModel.ShownSounds.IsFiltering)
            _viewModel.SelectedSounds = [.. ((DataGrid)sender).SelectedItems.OfType<SoundInfoViewModel>()];
    }

    private void SelectOtherSoundsAgain()
    {
        // While the search hides the sound whose values the window shows, the grid shows no selection: a click on a row must choose that row.
        if (_viewModel.ShownSounds.SelectedItem is null)
        {
            SoundList.UnselectAll();
            return;
        }

        foreach (SoundInfoViewModel sound in _viewModel.SelectedSounds.Where(_viewModel.ShownSounds.IsShown))
        {
            if (!SoundList.SelectedItems.Contains(sound))
                _ = SoundList.SelectedItems.Add(sound);
        }
    }

    private void SamplesSelectionChanged(object sender, SelectionChangedEventArgs e) =>
        _viewModel.SelectedSamples = [.. ((DataGrid)sender).SelectedItems.OfType<SampleViewModel>()];

    private void RecentMenuSubmenuOpened(object sender, RoutedEventArgs e)
    {
        for (int i = RecentMenu.Items.IndexOf(RecentSeparator) - 1; i >= 0; i--)
            RecentMenu.Items.RemoveAt(i);

        for (int i = 0; i < _viewModel.RecentFiles.Count; i++)
        {
            var file = _viewModel.RecentFiles[i];
            var command = Commands.Create(SoundToolCommandIds.FileOpen, new OpenCatalogArguments(file));
            RecentMenu.Items.Insert(i, new MenuItem { Header = new TextBlock { Text = file }, Command = command });
        }
    }

    // Only a row plays its sound: a double-click on a column header or on the scroll bar does not.
    private void SoundListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if ((e.OriginalSource as DependencyObject).FindAncestorOrSelf<DataGridRow>() is not null)
            Commands[SoundToolCommandIds.SoundPlay].Execute(null);
    }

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

        WadSoundPlayer.StopSample();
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
                Dispatcher.BeginInvoke(new Action(() => Commands.Create(SoundToolCommandIds.FileOpen, new OpenCatalogArguments(filename)).Execute(null)));
        }

        handled = true;
        return IntPtr.Zero;
    }
}
