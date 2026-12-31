#nullable enable

using DarkUI.WPF.Extensions;
using SoundTool.Commands;
using SoundTool.ExtensionHosting;
using SoundTool.Extensions;
using SoundTool.Settings;
using SoundTool.ViewModels;
using System;
using System.Collections.Generic;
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
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Extensions.Panels;
using PopUpInfo = TombLib.WPF.PopUpInfo;

namespace SoundTool;

/// <summary>WPF shell responsible only for window lifecycle and native message routing.</summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly SoundToolExtensionMessages _extensionMessages;
    private readonly PopUpInfo _popup = new();
    private bool _closeConfirmed;

    public MainWindow(
        ISoundToolSettingsStore settings,
        MainViewModel viewModel,
        HostCommands commands,
        HostCommandTitles titles,
        ShortcutTexts shortcuts,
        ExtensionsMenu extensions,
        ToolWindowPanels extensionPanels,
        ExtensionStatusBar statusItems,
        SoundToolExtensionMessages extensionMessages)
    {
        _viewModel = viewModel;
        _extensionMessages = extensionMessages;
        Commands = commands;
        Titles = titles;
        Shortcuts = shortcuts;
        InitializeComponent();
        DataContext = viewModel;

        extensions.Fill(ExtensionsMenuItem, id => commands[id]);
        extensions.AddPanels(ExtensionsMenuItem, id => commands[id]);
        extensionPanels.Attach(this);
        statusItems.Attach(Bar, ExtensionItems, id => commands[id]);
        extensions.AddTo(SoundList.ContextMenu, SoundMenus.Sound, id => commands[id]);
        _extensionMessages.Shown += ShowExtensionMessage;

        // Like the WinForms list, sounds are shown sorted by id.
        SoundList.Items.SortDescriptions.Add(new SortDescription(nameof(SoundInfoViewModel.Id), ListSortDirection.Ascending));
        SoundList.Columns[0].SortDirection = ListSortDirection.Ascending;
        viewModel.GetShownSounds = () => SoundList.Items.OfType<SoundInfoViewModel>();

        viewModel.SelectInList = SelectInList;
        viewModel.ApplySearch = SearchField.ApplySearchText;
        viewModel.CommitInput = TypedNumber.Commit;
        viewModel.CommitFinishedInput = TypedNumber.CommitFinished;
        TypedNumber.CommitWithoutKeyboard(this);

        Closing += WindowClosing;
        WindowConfiguration.ConfigureWindow(this, new SettingsWindowPlacementStore(settings), "Main");

        // The last chance for a change whose write failed: the place of a minimized window is not kept, so its closing need not write anything.
        Closed += (_, _) =>
        {
            _extensionMessages.Shown -= ShowExtensionMessage;
            _popup.Dispose();
            settings.Flush();
        };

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

    // The popup takes its place from the window, so there is none before the window is shown.
    private void ShowExtensionMessage(string text, PopupType type)
    {
        if (IsLoaded)
            PopUpInfo.Show(_popup, null, (FrameworkElement)Content, text, type);
    }

    // A row that the search hides leaves the selection of the grid, but not the one of the user.
    private void SoundsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_viewModel.ShownSounds.IsFiltering)
            _viewModel.SelectedSounds = [.. ((DataGrid)sender).SelectedItems.OfType<SoundInfoViewModel>()];
    }

    // The grid has the first one already. It reports each row that comes or goes.
    private void SelectInList(IReadOnlyList<SoundInfoViewModel> sounds)
    {
        foreach (SoundInfoViewModel sound in SoundList.SelectedItems.OfType<SoundInfoViewModel>().Except(sounds).ToList())
            SoundList.SelectedItems.Remove(sound);

        AddToSelection(sounds);
    }

    private void SelectOtherSoundsAgain()
    {
        // While the search hides the sound whose values the window shows, the grid shows no selection: a click on a row must choose that row.
        if (_viewModel.ShownSounds.SelectedItem is null)
        {
            SoundList.UnselectAll();
            return;
        }

        AddToSelection(_viewModel.SelectedSounds.Where(_viewModel.ShownSounds.IsShown));
    }

    private void AddToSelection(IEnumerable<SoundInfoViewModel> sounds)
    {
        foreach (SoundInfoViewModel sound in sounds)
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
