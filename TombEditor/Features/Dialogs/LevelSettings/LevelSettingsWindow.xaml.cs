#nullable enable

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.Extensions;
using TombEditor.Features.Dialogs.TexturePreview;
using TombEditor.Features.Dialogs.WadPreview;
using TombEditor.Settings;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.LevelSettings;

public partial class LevelSettingsWindow : DialogView
{
    // The gaps between a preview and the edge of the window, and between a preview and its cell.
    private const double PreviewMargin = 5.0;

    private Window? _preview;

    public LevelSettingsWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => SettingsWindowPlacementStore.Remember(this, Editor.Instance.Settings, "LevelSettings");
        Closed += (_, _) =>
        {
            _preview?.Close();
            (DataContext as IDisposable)?.Dispose();
        };
        DataContextChanged += OnDataContextChanged;
    }

    // The NG sound area columns are only meaningful for TRNG levels.
    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is not LevelSettingsWindowViewModel viewModel)
            return;

        UpdateAreaColumns(viewModel);
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(LevelSettingsWindowViewModel.HasSoundAreas))
                UpdateAreaColumns(viewModel);
        };
    }

    private void UpdateAreaColumns(LevelSettingsWindowViewModel viewModel)
    {
        var visibility = viewModel.HasSoundAreas ? Visibility.Visible : Visibility.Collapsed;
        AreaColumn.Visibility = visibility;
        OriginalIdColumn.Visibility = visibility;
    }

    // Right-clicking a cell selects it first so the context menu copies that cell.
    private void PathVariables_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
            return;

        var cell = source as DataGridCell ?? source.FindAncestor<DataGridCell>();

        if (cell is null)
            return;

        PathVariablesGrid.SelectedCells.Clear();
        PathVariablesGrid.SelectedCells.Add(new DataGridCellInfo(cell));
    }

    private void CopyPathVariable_Click(object sender, RoutedEventArgs e)
    {
        if (PathVariablesGrid.SelectedCells is not [{ Item: PathVariableRow row } cell, ..])
            return;

        Clipboard.SetText(cell.Column == PathVariablesGrid.Columns[0] ? row.Variable : row.Value);
    }

    private void ShowTexturePreview_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TextureRow row })
            ShowPreview(sender, new TexturePreviewWindow { DataContext = new TexturePreviewWindowViewModel(row.Texture) });
    }

    private void ShowWadPreview_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: WadRow { Wad.Wad: { } wad } })
            ShowPreview(sender, new WadPreviewWindow(Editor.Instance) { DataContext = new WadPreviewWindowViewModel(wad) });
    }

    /// <summary>Shows a preview next to the clicked cell; it closes when it loses focus and replaces any previous one.</summary>
    private void ShowPreview(object anchor, Window preview)
    {
        _preview?.Close();

        var button = (FrameworkElement)anchor;
        var scale = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;

        Point position = FitPreview(
            GetScreenBounds(button, scale),
            GetScreenBounds(this, scale),
            new Size(preview.Width, preview.Height));

        preview.Owner = HostWindow;
        preview.WindowStartupLocation = WindowStartupLocation.Manual;
        preview.Left = position.X;
        preview.Top = position.Y;
        preview.Closed += (_, _) =>
        {
            if (ReferenceEquals(_preview, preview))
                _preview = null;
        };

        _preview = preview;
        preview.Show();
    }

    private static Rect GetScreenBounds(FrameworkElement element, double scale)
    {
        Point origin = element.PointToScreen(default);

        return new Rect(origin.X * scale, origin.Y * scale, element.ActualWidth, element.ActualHeight);
    }

    /// <summary>
    /// Finds the place of a preview: left of its cell, so that the rows stay readable, centered on it and inside the window from top to bottom. It never starts left of the screen.
    /// </summary>
    internal static Point FitPreview(Rect cell, Rect window, Size preview)
    {
        double left = Math.Max(cell.Left - preview.Width - PreviewMargin, SystemParameters.VirtualScreenLeft);
        double top = cell.Top + ((cell.Height - preview.Height) / 2.0);

        top = Math.Min(top, window.Bottom - preview.Height - PreviewMargin);
        top = Math.Max(top, window.Top + PreviewMargin);

        return new Point(left, top);
    }
}
