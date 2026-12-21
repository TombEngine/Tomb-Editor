#nullable enable

using System.Windows;
using System.Windows.Controls;

namespace TombEditor.Features.DockableViews.ResourcePreview;

/// <summary>
/// The preview of a level resource in a browser panel: the native preview while a resource is loaded, and otherwise the empty state of
/// <see cref="ResourcePreviewViewModel"/>, which a click turns into the load or replace dialog.
/// </summary>
public partial class ResourcePreviewView : UserControl
{
    public ResourcePreviewView()
        => InitializeComponent();

    /// <summary>Gets or sets the native preview, shown while the resource is available.</summary>
    public UIElement? Preview
    {
        get => PreviewHost.Child;
        set => PreviewHost.Child = value;
    }
}
