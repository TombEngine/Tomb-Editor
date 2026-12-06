using DarkUI.WPF;
using DarkUI.WPF.Theming;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace TombLib.WPF.Theming;

/// <summary>
/// Keeps WPF content that sits in a WinForms <c>ElementHost</c> in step with the theme of the application.
/// </summary>
/// <remarks>
/// <para>
/// WPF tells the elements that read a <c>DynamicResource</c> about a change of <see cref="Application.Resources"/> only for the trees of
/// <see cref="Application.Windows"/>. The root of an <c>ElementHost</c> is no window, so a palette swap by <see cref="ThemeManager"/>, and a
/// colour that a theme of an editor writes into the resources of the application, reach the popups and the windows that are created afterwards
/// and leave the content that exists in its old colours. A registered root is refreshed after the palette changes, and again when
/// <see cref="RequestRefresh"/> is called by something that writes colours.
/// </para>
/// <para>
/// The root also gets the text colour of the palette as its inherited foreground, because no window above it supplies one: an element that
/// takes its colour from its parent would otherwise be black on a dark palette. It gets the text rendering of the theme the same way (the rendering
/// mode, the formatting mode and the font family), because WPF applies a mode only on a root whose own style or template sets it.
/// </para>
/// <para>Call every member on the UI thread.</para>
/// </remarks>
public static class HostedThemeRoots
{
    private const string TextBrushKey = "Brush_Text";
    private const string FontFamilyKey = "Text_FontFamily";
    private const string FormattingModeKey = "Text_FormattingMode";
    private const string RenderingModeKey = "Text_RenderingMode";
    private const string MarkerKey = "HostedThemeRoots.Marker";

    private static readonly List<WeakReference<FrameworkElement>> s_roots = [];
    private static readonly ConditionalWeakTable<FrameworkElement, ResourceDictionary> s_markers = new();

    private static bool s_isSubscribed;
    private static bool s_isRefreshPending;

    /// <summary>
    /// Makes a root follow the theme, and gives it the text colour of the palette.
    /// </summary>
    /// <param name="root">The root element that an <c>ElementHost</c> shows.</param>
    public static void Register(FrameworkElement root)
    {
        ArgumentNullException.ThrowIfNull(root);

        if (!Contains(root))
            s_roots.Add(new WeakReference<FrameworkElement>(root));

        root.SetResourceReference(TextElement.ForegroundProperty, TextBrushKey);
        root.SetResourceReference(TextOptions.TextRenderingModeProperty, RenderingModeKey);
        root.SetResourceReference(TextOptions.TextFormattingModeProperty, FormattingModeKey);
        root.SetResourceReference(TextElement.FontFamilyProperty, FontFamilyKey);

        if (s_isSubscribed)
            return;

        ThemeManager.ThemeDefinitionChanged += HandleThemeChanged;
        s_isSubscribed = true;
    }

    /// <summary>
    /// Stops following the theme for a root that goes away.
    /// </summary>
    /// <param name="root">The root that was registered.</param>
    public static void Unregister(FrameworkElement root)
    {
        ArgumentNullException.ThrowIfNull(root);

        s_roots.RemoveAll(reference => !reference.TryGetTarget(out FrameworkElement? target) || ReferenceEquals(target, root));

        if (s_markers.TryGetValue(root, out ResourceDictionary? marker))
        {
            root.Resources.MergedDictionaries.Remove(marker);
            s_markers.Remove(root);
        }

        root.ClearValue(TextElement.ForegroundProperty);
        root.ClearValue(TextOptions.TextRenderingModeProperty);
        root.ClearValue(TextOptions.TextFormattingModeProperty);
        root.ClearValue(TextElement.FontFamilyProperty);
    }

    /// <summary>
    /// Asks every registered root to resolve its resources again once the code that is running has finished, so a palette swap and the colours that follow it are one refresh.
    /// </summary>
    public static void RequestRefresh()
    {
        if (s_isRefreshPending || s_roots.Count == 0)
            return;

        s_isRefreshPending = true;

        Dispatcher dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            s_isRefreshPending = false;
            RefreshAll();
        });
    }

    /// <summary>
    /// Makes every registered root resolve its resources again now.
    /// </summary>
    public static void RefreshAll()
    {
        s_roots.RemoveAll(static reference => !reference.TryGetTarget(out _));

        foreach (WeakReference<FrameworkElement> reference in s_roots.ToArray())
        {
            if (reference.TryGetTarget(out FrameworkElement? root))
                Refresh(root);
        }
    }

    /// <summary>
    /// Makes a root and everything below it resolve its resources again now.
    /// </summary>
    /// <remarks>
    /// Clearing a dictionary is the change that WPF treats as catastrophic: every resource reference below the owners of the dictionary resolves again.
    /// That is the notice that <see cref="Application.Resources"/> does not give. The root keeps one empty dictionary of its own for it.
    /// </remarks>
    /// <param name="root">The root of the content.</param>
    public static void Refresh(FrameworkElement root)
    {
        ArgumentNullException.ThrowIfNull(root);

        if (!s_markers.TryGetValue(root, out ResourceDictionary? marker))
        {
            marker = new ResourceDictionary();

            root.Resources.MergedDictionaries.Add(marker);
            s_markers.Add(root, marker);
        }

        // An empty dictionary tells nothing when it is cleared, so it holds one entry to lose.
        marker[MarkerKey] = true;
        marker.Clear();
    }

    private static bool Contains(FrameworkElement root)
    {
        foreach (WeakReference<FrameworkElement> reference in s_roots)
        {
            if (reference.TryGetTarget(out FrameworkElement? target) && ReferenceEquals(target, root))
                return true;
        }

        return false;
    }

    private static void HandleThemeChanged(ThemeDefinition theme)
        => RequestRefresh();
}
