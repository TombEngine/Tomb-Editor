using DarkUI.WPF.Theming;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace DarkUI.WPF;

/// <summary>
/// Reads the tokens of the applied theme for code that draws with a <see cref="DrawingContext"/> or builds a brush, a pen or an icon and so cannot use a
/// <c>DynamicResource</c>, and follows a change of the theme while an element is loaded.
/// </summary>
/// <remarks>
/// <para>
/// A caller keeps what it resolves and resolves again when the theme changes (<see cref="WhenChanged"/>). Every brush and pen is frozen. A token that
/// is not merged resolves to <see cref="Colors.Transparent"/> and leaves a line in the debug output, so a missing token draws nothing instead of a literal
/// colour that no theme can change.
/// </para>
/// <para>
/// A key may be a colour token (<c>Color_Surface</c>) or a brush token (<c>Brush_Surface</c>); both give the colour of the token. Pass the element that
/// draws as <c>scope</c> to read the resources of its tree (a hosted element can have a dictionary of its own); without it the application resources
/// are read.
/// </para>
/// </remarks>
public static class ThemeTokens
{
    /// <summary>Gets the colour of a token.</summary>
    /// <param name="key">The token key, a <c>Color_</c> or a <c>Brush_</c> key.</param>
    /// <param name="scope">The element whose resources are read, or <see langword="null"/> for the application resources.</param>
    /// <returns>The colour, or <see cref="Colors.Transparent"/> when no such token is merged.</returns>
    public static Color Color(string key, FrameworkElement? scope = null)
    {
        object? resource = scope is not null ? scope.TryFindResource(key) : Application.Current?.TryFindResource(key);

        switch (resource)
        {
            case Color color:
                return color;
            case SolidColorBrush brush:
                return brush.Color;
            default:
                Debug.WriteLine($"DarkUI.WPF: the token '{key}' is not merged; it draws nothing.");

                return Colors.Transparent;
        }
    }

    /// <summary>Gets a frozen solid brush with the colour of a token, optionally more transparent.</summary>
    /// <param name="key">The token key, a <c>Color_</c> or a <c>Brush_</c> key.</param>
    /// <param name="opacity">A factor from 0 to 1 for the alpha of the token colour.</param>
    /// <param name="scope">The element whose resources are read, or <see langword="null"/> for the application resources.</param>
    /// <returns>The brush; transparent when no such token is merged.</returns>
    public static SolidColorBrush Brush(string key, double opacity = 1.0, FrameworkElement? scope = null)
    {
        Color color = Color(key, scope);

        if (opacity < 1.0)
            color.A = (byte)Math.Round(color.A * Math.Clamp(opacity, 0.0, 1.0));

        var brush = new SolidColorBrush(color);

        brush.Freeze();

        return brush;
    }

    /// <summary>Gets a frozen pen with the colour of a token, optionally more transparent.</summary>
    /// <param name="key">The token key, a <c>Color_</c> or a <c>Brush_</c> key.</param>
    /// <param name="thickness">The thickness of the pen.</param>
    /// <param name="opacity">A factor from 0 to 1 for the alpha of the token colour.</param>
    /// <param name="scope">The element whose resources are read, or <see langword="null"/> for the application resources.</param>
    /// <returns>The pen; transparent when no such token is merged.</returns>
    public static Pen Pen(string key, double thickness, double opacity = 1.0, FrameworkElement? scope = null)
    {
        var pen = new Pen(Brush(key, opacity, scope), thickness);

        pen.Freeze();

        return pen;
    }

    /// <summary>
    /// Calls an action when the theme changes while an element is loaded, and once when the element loads (the theme may have changed while it was not).
    /// </summary>
    /// <remarks>
    /// <see cref="ThemeManager.ThemeDefinitionChanged"/> is a static event, so a subscriber that stays subscribed is never collected. The element is subscribed only
    /// between <see cref="FrameworkElement.Loaded"/> and <see cref="FrameworkElement.Unloaded"/>, so a view that goes away does not stay alive through it. Call it
    /// once, in the constructor; an element that is loaded already is subscribed at once and the action is called then too.
    /// </remarks>
    /// <param name="element">The element that follows the theme.</param>
    /// <param name="action">What to do on a change: invalidate, resolve the tokens again.</param>
    /// <param name="deferred">
    /// <see langword="true"/> to run the action for a change through the dispatcher of the element, after every subscriber of the event has run, for an action that reads what another
    /// subscriber of the event updates (a cache of icons); the call on load stays at once.
    /// </param>
    /// <returns>An object that ends the subscription for good (for an element that is disposed before it is unloaded).</returns>
    public static IDisposable WhenChanged(FrameworkElement element, Action action, bool deferred = false)
    {
        var subscription = new Subscription(element, action, deferred);

        if (element.IsLoaded)
            subscription.Attach();

        return subscription;
    }

    private sealed class Subscription : IDisposable
    {
        private readonly FrameworkElement _element;
        private readonly Action _action;
        private readonly bool _deferred;

        private bool _isAttached;
        private bool _isDisposed;

        public Subscription(FrameworkElement element, Action action, bool deferred)
        {
            _element = element;
            _action = action;
            _deferred = deferred;

            element.Loaded += OnLoaded;
            element.Unloaded += OnUnloaded;
        }

        public void Attach()
        {
            if (_isDisposed)
                return;

            if (!_isAttached)
            {
                ThemeManager.ThemeDefinitionChanged += OnThemeChanged;
                _isAttached = true;
            }

            // The theme may have changed while the element was not loaded.
            _action();
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _element.Loaded -= OnLoaded;
            _element.Unloaded -= OnUnloaded;
            Detach();
        }

        private void Detach()
        {
            if (!_isAttached)
                return;

            ThemeManager.ThemeDefinitionChanged -= OnThemeChanged;
            _isAttached = false;
        }

        // Loaded can be raised after the element left the tree again (a window that closes at once): an element that is not loaded must not subscribe, or it is never collected.
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_element.IsLoaded)
                Attach();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
            => Detach();

        private void OnThemeChanged(ThemeDefinition definition)
        {
            if (_deferred)
                _ = _element.Dispatcher.BeginInvoke(_action);
            else
                _action();
        }
    }
}
