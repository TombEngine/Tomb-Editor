using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using DarkUI.WPF.CustomControls;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// Builds the content variants of the matrix, walks the visual tree, and forces the states that need a mouse or a keyboard.
/// </summary>
internal static class ElementKit
{
    private static readonly Lazy<ImageSource> s_icon = new(CreateIcon);

    private static readonly BindingFlags s_nonPublicStatic = BindingFlags.NonPublic | BindingFlags.Static;

    /// <summary>The text that stands for any caption, tall and wide enough to show clipping.</summary>
    public const string SampleText = "Ag";

    /// <summary>Builds the content of a control. Every call returns a new element, because a visual cannot have two parents.</summary>
    public static object? CreateContent(ContentKind kind)
        => kind switch
        {
            ContentKind.Empty => null,
            ContentKind.Text => SampleText,
            ContentKind.Icon => CreateIconElement(),
            ContentKind.Rectangle => CreateRectangle(),
            ContentKind.IconAndText => CreateIconAndText(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };

    /// <summary>The content as an element, for the places that take an element and not an object, such as an item of a list.</summary>
    public static object? CreateItem(ContentKind kind)
        => kind == ContentKind.Empty ? null : CreateContent(kind);

    public static Image CreateIconElement()
        => new() { Source = s_icon.Value };

    public static Rectangle CreateRectangle()
        => new() { Width = 10, Height = 10, Fill = Brushes.Gray };

    public static StackPanel CreateIconAndText()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };

        panel.Children.Add(CreateIconElement());
        panel.Children.Add(new TextBlock { Text = SampleText });

        return panel;
    }

    /// <summary>Sets the keyed style of a variant. The implicit style is left alone when there is no key, because a local null would switch it off.</summary>
    public static T WithStyle<T>(T element, object? key)
        where T : FrameworkElement
    {
        if (key is not null)
            element.Style = FindStyle(key);

        return element;
    }

    public static Style FindStyle(object key)
        => (Style)Application.Current.FindResource(key);

    /// <summary>Walks the visual tree of an element, parents before children.</summary>
    public static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);

        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            yield return child;

            foreach (DependencyObject descendant in Descendants(child))
                yield return descendant;
        }
    }

    public static T? FindFirst<T>(DependencyObject root, Func<T, bool>? predicate = null)
        where T : DependencyObject
        => Descendants(root).OfType<T>().FirstOrDefault(item => predicate is null || predicate(item));

    /// <summary>Reads the colour of a solid brush, and fails the test when the brush is missing or is not a solid one.</summary>
    public static Color ColorOf(Brush? brush)
        => brush is SolidColorBrush solid ? solid.Color : throw new AssertFailedException($"Expected a solid brush, found {brush?.GetType().Name ?? "null"}.");

    /// <summary>Finds a descendant, and fails the test when there is none.</summary>
    public static T FindRequired<T>(DependencyObject root, Func<T, bool>? predicate = null)
        where T : DependencyObject
        => FindFirst(root, predicate) ?? throw new AssertFailedException($"{root.GetType().Name} has no {typeof(T).Name} descendant{(predicate is null ? string.Empty : " that matches")}.");

    /// <summary>Finds a part of the template by its name, and fails the test when there is none.</summary>
    public static FrameworkElement FindRequiredPart(FrameworkElement root, string name)
        => FindPart(root, name) ?? throw new AssertFailedException($"{root.GetType().Name} has no part named {name}.");

    /// <summary>Finds a part of the template by its name, as the type that the test expects, and fails the test when there is none.</summary>
    public static T FindRequiredPart<T>(FrameworkElement root, string name)
        where T : FrameworkElement
        => FindRequiredPart(root, name) as T ?? throw new AssertFailedException($"The part {name} of {root.GetType().Name} is not a {typeof(T).Name}.");

    /// <summary>Finds a part of the template by its name.</summary>
    public static FrameworkElement? FindPart(FrameworkElement root, string name)
        => Descendants(root).OfType<FrameworkElement>().FirstOrDefault(element => string.Equals(element.Name, name, StringComparison.Ordinal));

    /// <summary>Runs the dispatcher down to <see cref="DispatcherPriority.ApplicationIdle"/>, so that triggers and bindings settle as in a real window.</summary>
    public static void Settle()
    {
        var frame = new DispatcherFrame();

        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }

    /// <summary>Forces a state on an element. The element is not shown, so no real input can change it again.</summary>
    public static void ForceState(FrameworkElement element, PrimitiveState state)
    {
        switch (state)
        {
            case PrimitiveState.Normal:
                break;

            case PrimitiveState.Hover:
                SetReadOnly(element, "IsMouseOverPropertyKey", true);
                SetReadOnly(element, "IsMouseDirectlyOverPropertyKey", true);

                if (element is MenuItem)
                    SetReadOnly(element, typeof(MenuItem), "IsHighlightedPropertyKey", true);

                break;

            case PrimitiveState.Pressed:
                SetReadOnly(element, "IsMouseOverPropertyKey", true);
                SetReadOnly(element, "IsMouseDirectlyOverPropertyKey", true);

                if (element is ButtonBase)
                {
                    MethodInfo setter = typeof(ButtonBase).GetProperty(nameof(ButtonBase.IsPressed))?.GetSetMethod(nonPublic: true)
                        ?? throw new MissingMethodException(nameof(ButtonBase), "set_IsPressed");

                    setter.Invoke(element, [true]);
                }

                if (element is MenuItem)
                {
                    SetReadOnly(element, typeof(MenuItem), "IsHighlightedPropertyKey", true);
                    SetReadOnly(element, typeof(MenuItem), "IsPressedPropertyKey", true);
                }

                break;

            case PrimitiveState.Focused:
                SetReadOnly(element, "IsFocusedPropertyKey", true);
                SetReadOnly(element, "IsKeyboardFocusedPropertyKey", true);
                SetReadOnly(element, "IsKeyboardFocusWithinPropertyKey", true);
                break;

            case PrimitiveState.Disabled:
                element.IsEnabled = false;
                break;

            case PrimitiveState.Checked:
                switch (element)
                {
                    case ToggleButton toggle:
                        toggle.IsChecked = true;
                        break;

                    case MenuItem menuItem:
                        menuItem.IsChecked = true;
                        break;

                    default:
                        throw new InvalidOperationException(element.GetType().Name + " has no checked state.");
                }

                break;

            case PrimitiveState.SelectionActive:
                ForceSelectionActive(element);

                if (element is TabControl tabs)
                    ForceTabStripFocus(tabs);

                break;

            case PrimitiveState.Active:
                ((SectionHeader)element).IsActive = true;
                break;

            case PrimitiveState.WithText:
                ((TextBox)element).Text = " ";
                break;

            case PrimitiveState.CheckedHover:
                ForceState(element, PrimitiveState.Checked);
                ForceState(element, PrimitiveState.Hover);
                break;

            case PrimitiveState.Default:
                ((Button)element).IsDefault = true;
                break;

            case PrimitiveState.Selected:
                switch (element)
                {
                    case Selector selector:
                        selector.SelectedIndex = 0;
                        break;

                    case TreeViewItem treeItem:
                        treeItem.IsSelected = true;
                        break;

                    case ListBoxItem listItem:
                        listItem.IsSelected = true;
                        break;

                    case TabItem tabItem:
                        tabItem.IsSelected = true;
                        break;

                    default:
                        throw new InvalidOperationException(element.GetType().Name + " has no selected state.");
                }

                break;

            case PrimitiveState.StatusInformation:
                SetStatus(element, StatusSeverity.Information);
                break;

            case PrimitiveState.StatusSuccess:
                SetStatus(element, StatusSeverity.Success);
                break;

            case PrimitiveState.StatusWarning:
                SetStatus(element, StatusSeverity.Warning);
                break;

            case PrimitiveState.StatusError:
                SetStatus(element, StatusSeverity.Error);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(state), state, null);
        }
    }

    /// <summary>
    /// Makes the selection of a list look active, as when the list has the keyboard focus. The property is read-only and follows the focus, and the
    /// element is not shown, so the test sets it.
    /// </summary>
    /// <param name="element">The list box, tree view or data grid. The property is inherited, so its items follow.</param>
    public static void ForceSelectionActive(FrameworkElement element)
        => SetReadOnly(element, typeof(Selector), "IsSelectionActivePropertyKey", true);

    /// <summary>
    /// Makes the tab items of a tab control look as if the keyboard focus were on the tab strip, which is what turns the selected sidebar tab
    /// active. The page of a tab is not inside its item, so the keyboard focus within a field of the page does not reach the item.
    /// </summary>
    /// <param name="tabs">The tab control.</param>
    public static void ForceTabStripFocus(TabControl tabs)
    {
        foreach (TabItem item in tabs.Items.OfType<TabItem>())
            SetReadOnly(item, "IsKeyboardFocusWithinPropertyKey", true);
    }

    /// <summary>Formats a size or a rectangle with two decimals and no locale, the form of the golden files.</summary>
    public static string Format(double value)
        => Math.Round(value, 2).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    public static string Format(Size size)
        => $"{Format(size.Width)}x{Format(size.Height)}";

    public static string Format(Rect rect)
        => $"{Format(rect.X)},{Format(rect.Y)} {Format(rect.Width)}x{Format(rect.Height)}";

    public static string Format(Thickness thickness)
        => $"{Format(thickness.Left)},{Format(thickness.Top)},{Format(thickness.Right)},{Format(thickness.Bottom)}";

    // An InfoBar has a severity of its own; every other element reports through the attached property.
    private static void SetStatus(FrameworkElement element, StatusSeverity severity)
    {
        if (element is InfoBar bar)
            bar.Severity = severity;
        else
            Status.SetSeverity(element, severity);
    }

    private static void SetReadOnly(FrameworkElement element, string keyName, bool value)
        => SetReadOnly(element, typeof(UIElement), keyName, value);

    /// <summary>Sets a read-only dependency property of an element through the non-public key that its owner declares.</summary>
    public static void SetReadOnly(FrameworkElement element, Type owner, string keyName, bool value)
    {
        var key = owner.GetField(keyName, s_nonPublicStatic)?.GetValue(null) as DependencyPropertyKey
            ?? throw new MissingFieldException(owner.FullName, keyName);

        element.SetValue(key, value);
    }

    private static ImageSource CreateIcon()
    {
        var drawing = new GeometryDrawing(Brushes.Gray, null, new RectangleGeometry(new Rect(0, 0, 16, 16)));
        var image = new DrawingImage(drawing);

        image.Freeze();

        return image;
    }
}
