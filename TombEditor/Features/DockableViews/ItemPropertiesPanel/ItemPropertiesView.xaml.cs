#nullable enable

using System.Windows.Controls;

namespace TombEditor.Features.DockableViews.ItemPropertiesPanel;

/// <summary>
/// Item properties panel. It hosts <c>LuaPropertyGridControl</c>, which shows what the <see cref="ItemPropertiesTracker"/> loads.
/// </summary>
public partial class ItemPropertiesView : UserControl
{
    private ItemPropertiesTracker? _tracker;

    public ItemPropertiesView()
    {
        InitializeComponent();
    }

    /// <summary>Shows the properties of the selected object from now on.</summary>
    /// <param name="tracker">What loads the properties, which the panel ends.</param>
    internal void Attach(ItemPropertiesTracker tracker)
    {
        _tracker = tracker;
        propertyGrid.ViewModel = tracker.Grid;
        tracker.ShowSelectedObject();
    }

    public void Cleanup()
        => _tracker?.Cleanup();
}
