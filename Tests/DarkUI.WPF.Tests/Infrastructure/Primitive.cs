using System.Windows;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>What a control shows inside: the content variants of the size matrix (plan, section 3.3).</summary>
internal enum ContentKind
{
    /// <summary>Nothing.</summary>
    Empty,

    /// <summary>The text "Ag".</summary>
    Text,

    /// <summary>A 16 px icon.</summary>
    Icon,

    /// <summary>A 10 by 10 rectangle.</summary>
    Rectangle,

    /// <summary>A 16 px icon next to the text "Ag", for the icon-and-text variants.</summary>
    IconAndText
}

/// <summary>A state that a pixel golden draws. Each one is forced on the element, because no mouse or keyboard exists offscreen.</summary>
internal enum PrimitiveState
{
    Normal,
    Hover,
    Pressed,
    Focused,
    Disabled,
    Checked,
    Default,
    Selected,

    /// <summary>A checked toggle with the pointer over it.</summary>
    CheckedHover,

    /// <summary>The selection of a list or a tab control looks active, as when the keyboard focus is inside it (<c>Selector.IsSelectionActive</c>).</summary>
    SelectionActive,

    /// <summary>A section header whose section is the active one (<c>SectionHeader.IsActive</c>).</summary>
    Active,

    /// <summary>A text box that has text. The text is a space, so the pixels stay free of rasterized text.</summary>
    WithText,

    /// <summary>The element reports a hint: <c>Status.Severity</c> is Information (for an <c>InfoBar</c>, its <c>Severity</c>).</summary>
    StatusInformation,

    /// <summary>The element reports success.</summary>
    StatusSuccess,

    /// <summary>The element reports a warning.</summary>
    StatusWarning,

    /// <summary>The element reports an error.</summary>
    StatusError
}

/// <summary>
/// One primitive or keyed variant of DarkUI.WPF in the matrix of the guard tests: how to build it, what content it takes, which states
/// its template draws, and which of its parts the size golden pins.
/// </summary>
internal sealed class Primitive
{
    private static readonly ContentKind[] s_allContents = [ContentKind.Empty, ContentKind.Text, ContentKind.Icon, ContentKind.Rectangle];

    /// <summary>The name of the primitive in the golden files, such as <c>Button.FlatIconOnly</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Builds the element with the given content. Called once for every cell, so the element is never shared.</summary>
    public required Func<ContentKind, FrameworkElement> Create { get; init; }

    /// <summary>The content variants that the size matrix measures.</summary>
    public ContentKind[] Contents { get; init; } = s_allContents;

    /// <summary>The states that the pixel golden draws, besides <see cref="PrimitiveState.Normal"/>.</summary>
    public PrimitiveState[] States { get; init; } = [];

    /// <summary>The content of the pixel golden. It is text-free, because text rasterization differs between machines.</summary>
    public ContentKind PixelContent { get; init; } = ContentKind.Rectangle;

    /// <summary>The size of the slot that the size golden arranges the element in.</summary>
    public Size Slot { get; init; } = new(200, 100);

    /// <summary>Gets a value that says whether the template draws text of its own (the percentage of a progress bar), which the pixel golden hides.</summary>
    public bool HidesTemplateText { get; init; }

    /// <summary>Gets a value that says whether the element cannot be a child, so the pixel golden draws it through a brush (a context menu or a tool tip).</summary>
    public bool IsDetached { get; init; }

    /// <summary>Gets a value that says whether the pixel golden draws this primitive. A primitive that draws nothing without text is left out.</summary>
    public bool DrawsPixels { get; init; } = true;

    /// <summary>The size of one cell of the pixel golden.</summary>
    public Size Cell { get; init; } = new(104, 40);

    /// <summary>Finds the element that a state is forced on, when it is not the root (the first item of a menu for its hover, for example).</summary>
    public Func<FrameworkElement, PrimitiveState, FrameworkElement?>? StateTarget { get; init; }

    /// <summary>Finds the part that is the content of the element, when it is not the first presenter.</summary>
    public Func<FrameworkElement, FrameworkElement?>? ContentPart { get; init; }

    /// <summary>The further parts whose rectangle the size golden pins, by name (an item, a header, a row).</summary>
    public IReadOnlyList<KeyValuePair<string, Func<FrameworkElement, FrameworkElement?>>> Parts { get; init; } = [];

    /// <summary>Finds the content of a popup that the element owns, which the size golden measures without opening the popup.</summary>
    public Func<FrameworkElement, FrameworkElement?>? PopupChild { get; init; }

    /// <summary>Builds the element and initializes it, which is when WPF looks up the implicit style of an element made in code.</summary>
    public FrameworkElement Build(ContentKind content)
    {
        FrameworkElement element = Create(content);

        element.BeginInit();
        element.EndInit();

        return element;
    }

    public override string ToString()
        => Name;
}
