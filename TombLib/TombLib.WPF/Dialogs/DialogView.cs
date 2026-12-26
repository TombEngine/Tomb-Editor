using DarkUI.WPF;
using DarkUI.WPF.Extensions;
using Nickelony.Toolkit.Modal;
using Nickelony.Toolkit.Windowing.Wpf;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using TombLib.WPF.Input;

namespace TombLib.WPF.Dialogs;

/// <summary>
/// The base of the view of an editor dialog: the content that the window of the dialog service shows, which knows when that window closes and where
/// the keyboard focus starts.
/// </summary>
/// <remarks>
/// <para>
/// A dialog view is content and never a window, because the dialog service supplies the window. A view that has to react to the end of its dialog,
/// such as one that releases a rendering panel, handles <see cref="Closed"/>.
/// </para>
/// <para>
/// The window of the service sizes itself to its content. A view whose dialog had a window of a set size states that size with
/// <see cref="WindowWidth"/> and <see cref="WindowHeight"/>, and the rest of what its window had (the largest size, the start location, the resize
/// mode and <see cref="WindowOptions.ShowMinMaxButtonsProperty"/>) with the other window properties. The view applies them once the window is on
/// screen, before its first frame, when <see cref="DialogViewModel.Opened"/> occurs. The smallest size and whether the window can be resized are
/// the options of the dialog in its <see cref="DialogCatalog"/>.
/// </para>
/// </remarks>
public class DialogView : UserControl, IModalContent
{
    /// <summary>Identifies the <see cref="WindowWidth"/> dependency property.</summary>
    public static readonly DependencyProperty WindowWidthProperty = DependencyProperty.Register(
        nameof(WindowWidth), typeof(double), typeof(DialogView), new PropertyMetadata(double.NaN, HandleWindowSizeChanged));

    /// <summary>Identifies the <see cref="WindowHeight"/> dependency property.</summary>
    public static readonly DependencyProperty WindowHeightProperty = DependencyProperty.Register(
        nameof(WindowHeight), typeof(double), typeof(DialogView), new PropertyMetadata(double.NaN, HandleWindowSizeChanged));

    /// <summary>Identifies the <see cref="WindowMaxWidth"/> dependency property.</summary>
    public static readonly DependencyProperty WindowMaxWidthProperty = DependencyProperty.Register(
        nameof(WindowMaxWidth), typeof(double), typeof(DialogView), new PropertyMetadata(double.PositiveInfinity));

    /// <summary>Identifies the <see cref="WindowMaxHeight"/> dependency property.</summary>
    public static readonly DependencyProperty WindowMaxHeightProperty = DependencyProperty.Register(
        nameof(WindowMaxHeight), typeof(double), typeof(DialogView), new PropertyMetadata(double.PositiveInfinity));

    /// <summary>Identifies the <see cref="WindowStartupLocation"/> dependency property.</summary>
    public static readonly DependencyProperty WindowStartupLocationProperty = DependencyProperty.Register(
        nameof(WindowStartupLocation), typeof(WindowStartupLocation), typeof(DialogView), new PropertyMetadata(WindowStartupLocation.CenterOwner));

    /// <summary>Identifies the <see cref="WindowResizeMode"/> dependency property.</summary>
    public static readonly DependencyProperty WindowResizeModeProperty = DependencyProperty.Register(
        nameof(WindowResizeMode), typeof(ResizeMode?), typeof(DialogView), new PropertyMetadata(null));

    private Window? _host;
    private DialogViewModel? _viewModel;
    private bool _isWindowApplied;

    /// <summary>Creates a view that follows the window that shows it.</summary>
    public DialogView()
    {
        // The view stands in for the window when no control has the focus, so the key bindings and the key handlers of the view, which were
        // the window's before, still see the keys. It is no tab stop and draws no focus.
        Focusable = true;
        IsTabStop = false;
        FocusVisualStyle = null;

        Loaded += HandleLoaded;
        DataContextChanged += HandleDataContextChanged;
    }

    /// <summary>Occurs when the window that shows the view has closed.</summary>
    public event EventHandler? Closed;

    /// <summary>Gets or sets the width that the window opens with, or <see cref="double.NaN"/> for the width of the view.</summary>
    /// <remarks>A width with no <see cref="WindowHeight"/> gives a window whose height follows the view.</remarks>
    public double WindowWidth
    {
        get => (double)GetValue(WindowWidthProperty);
        set => SetValue(WindowWidthProperty, value);
    }

    /// <summary>Gets or sets the height that the window opens with, or <see cref="double.NaN"/> for the height of the view.</summary>
    /// <remarks>The height applies together with <see cref="WindowWidth"/>.</remarks>
    public double WindowHeight
    {
        get => (double)GetValue(WindowHeightProperty);
        set => SetValue(WindowHeightProperty, value);
    }

    /// <summary>Gets or sets the largest width of the window.</summary>
    public double WindowMaxWidth
    {
        get => (double)GetValue(WindowMaxWidthProperty);
        set => SetValue(WindowMaxWidthProperty, value);
    }

    /// <summary>Gets or sets the largest height of the window.</summary>
    public double WindowMaxHeight
    {
        get => (double)GetValue(WindowMaxHeightProperty);
        set => SetValue(WindowMaxHeightProperty, value);
    }

    /// <summary>Gets or sets where the window opens; defaults to the center of its owner.</summary>
    public WindowStartupLocation WindowStartupLocation
    {
        get => (WindowStartupLocation)GetValue(WindowStartupLocationProperty);
        set => SetValue(WindowStartupLocationProperty, value);
    }

    /// <summary>Gets or sets a resize mode that replaces the one of the dialog options, or <see langword="null"/> to keep it.</summary>
    public ResizeMode? WindowResizeMode
    {
        get => (ResizeMode?)GetValue(WindowResizeModeProperty);
        set => SetValue(WindowResizeModeProperty, value);
    }

    /// <summary>Gets the window that shows the view, or <see langword="null"/> before it is shown.</summary>
    protected Window? HostWindow
        => Window.GetWindow(this);

    /// <inheritdoc/>
    /// <remarks>
    /// The element that <see cref="FocusManager.FocusedElement"/> names on the view takes the focus, as it did in the window. A view that names none
    /// takes the focus itself, which matches the window before: no control is focused, and the keys still reach the view.
    /// </remarks>
    bool IModalContent.TryFocusInitial()
    {
        // A window that is not active yet gives the keyboard focus, once it is activated, to the element that has its logical focus, which
        // Focus sets either way; so the focus is placed even when the call reports that the keyboard focus could not move yet.
        _ = (FindInitialFocus() ?? this).Focus();

        return true;
    }

    /// <inheritdoc/>
    void IModalContent.OnAccepting() { }

    // The view is no focus scope, so GetFocusedElement reports nothing for it, and an ElementName binding on the root of a view does not resolve
    // either; the element is the value, or the element of the view that the binding names.
    private IInputElement? FindInitialFocus()
    {
        if (GetValue(FocusManager.FocusedElementProperty) is IInputElement element)
            return element;

        return BindingOperations.GetBinding(this, FocusManager.FocusedElementProperty) is { ElementName: { } name } ? FindName(name) as IInputElement : null;
    }

    private static void HandleWindowSizeChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is DialogView { _host: { } host } view)
            view.ApplySize(host);
    }

    private void HandleDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.Opened -= HandleOpened;
            _viewModel.Closing -= HandleClosing;
        }

        _viewModel = e.NewValue as DialogViewModel;

        if (_viewModel is not null)
        {
            _viewModel.Opened += HandleOpened;
            _viewModel.Closing += HandleClosing;
        }
    }

    // The close button of a window takes no focus, so a number box would keep a number that is still typed to itself, and the dialog would close without it and without a question about it.
    private void HandleClosing(object? sender, EventArgs e)
    {
        if (HostWindow is { } host)
            TypedNumber.Commit(FocusManager.GetFocusedElement(host) as DependencyObject);
    }

    // The window of the service is on screen with the size of the view, and has not drawn its first frame yet.
    private void HandleOpened(object? sender, EventArgs e)
    {
        if (_isWindowApplied || HostWindow is not { } host)
            return;

        _isWindowApplied = true;

        if (_host is null)
            Attach(host);

        ApplyWindow(host);
    }

    private void HandleLoaded(object sender, RoutedEventArgs e)
    {
        if (_host is null && HostWindow is { } host)
            Attach(host);
    }

    private void Attach(Window host)
    {
        _host = host;
        host.Closed += HandleHostClosed;
    }

    private void ApplyWindow(Window host)
    {
        // The dialogs had no icon of their own, so the title bar shows none, as before.
        host.ClearValue(Window.IconProperty);

        if (ReadLocalValue(WindowOptions.ShowMinMaxButtonsProperty) != DependencyProperty.UnsetValue)
            WindowOptions.SetShowMinMaxButtons(host, WindowOptions.GetShowMinMaxButtons(this));

        if (WindowResizeMode is { } resizeMode)
            host.ResizeMode = resizeMode;

        // On a small screen, or one with a large scale, the size of the dialog could put its buttons below the edge of the screen; the content scrolls or is cut off instead.
        Size screen = GetScreenSize(host);

        host.MinWidth = Math.Min(host.MinWidth, screen.Width);
        host.MinHeight = Math.Min(host.MinHeight, screen.Height);

        host.MaxWidth = WindowMaxWidth;
        host.MaxHeight = WindowMaxHeight;

        ApplySize(host);

        nint nativeOwner = host.Owner is null ? host.GetVisibleOwner()?.Handle ?? 0 : 0;
        bool isOwned = host.Owner is not null || nativeOwner != 0;

        // A dialog that nothing owns, as in batch mode, can only be reached through a taskbar button of its own.
        if (!isOwned)
            host.ShowInTaskbar = true;

        WindowStartupLocation location = WindowStartupLocation;

        // A dialog of the registered native owner opens over it, as DialogOwner.Attach did for the windows that opened on the screen center.
        if (location == WindowStartupLocation.CenterScreen && nativeOwner != 0 && nativeOwner == DialogOwner.Handle)
            location = WindowStartupLocation.CenterOwner;

        if (location == WindowStartupLocation.CenterOwner && !isOwned)
            location = WindowStartupLocation.CenterScreen;

        host.WindowStartupLocation = location;

        // The kept size applies before the window is centered, as it did before the window was shown; a kept position, which is relative to the owner, wins over the center.
        if (DialogHost.GetPlacement(DataContext) is { } placement)
            WindowConfiguration.ConfigureWindow(host, placement.Store, placement.Key);

        // The window of the dialog service learns its size only once it is on screen, after the start location was applied with another size, so it is centered again now.
        _ = host.WindowStartupLocation switch
        {
            WindowStartupLocation.CenterOwner => host.TryCenterOverOwner(),
            WindowStartupLocation.CenterScreen => host.TryCenterOnCursorScreen(),
            _ => false
        };
    }

    // The monitor of the owner, which the dialog opens over; it can have another size and scale than the primary one.
    private static Size GetScreenSize(Window host)
        => WindowWorkArea.GetSize(host.Owner is { } owner ? new WindowInteropHelper(owner).Handle : host.GetVisibleOwner()?.Handle ?? 0);

    private void ApplySize(Window host)
    {
        double width = WindowWidth;

        if (double.IsNaN(width))
            return;

        double height = WindowHeight;
        Size screen = GetScreenSize(host);

        host.SizeToContent = double.IsNaN(height) ? SizeToContent.Height : SizeToContent.Manual;
        host.Width = Math.Min(width, screen.Width);

        if (!double.IsNaN(height))
            host.Height = Math.Min(height, screen.Height);

        host.UpdateLayout();
    }

    private void HandleHostClosed(object? sender, EventArgs e)
    {
        if (_host is { } host)
            host.Closed -= HandleHostClosed;

        _host = null;

        Closed?.Invoke(this, e);
    }
}
