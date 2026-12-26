#nullable enable

using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using DarkUI.WPF;

namespace TombEditor.Features.Dialogs.EventSetEditor;

/// <summary>The line in the event-set tree that shows between which rows a dragged row is put.</summary>
internal sealed class SetDropLineAdorner : Adorner
{
    private const double Thickness = 2.0;

    private double? _lineY;

    public SetDropLineAdorner(FrameworkElement tree) : base(tree)
    {
        IsHitTestVisible = false;
        IsClipEnabled = true;
    }

    /// <summary>Gets or sets the height of the line in the tree, or <see langword="null"/> for no line.</summary>
    public double? LineY
    {
        get => _lineY;
        set
        {
            if (_lineY == value)
                return;

            _lineY = value;
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (_lineY is not { } y)
            return;

        var brush = ThemeTokens.Brush("Color_Text", scope: (FrameworkElement)AdornedElement);
        drawingContext.DrawRectangle(brush, null, new Rect(0.0, y - (Thickness / 2.0), AdornedElement.RenderSize.Width, Thickness));
    }
}
