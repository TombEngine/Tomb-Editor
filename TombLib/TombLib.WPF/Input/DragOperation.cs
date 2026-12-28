using System.Windows;

namespace TombLib.WPF.Input;

/// <summary>Drags data to another view or program.</summary>
public static class DragOperation
{
    /// <summary>
    /// Runs a drag until the user drops the data or gives up. Windows can hold the data object of a drag long after that, so the drag then takes the data out of it: what was dragged often holds a
    /// whole level or wad.
    /// </summary>
    /// <param name="source">The element that the data is dragged from.</param>
    /// <param name="data">The data, or the data object that carries it, which is empty after the drag.</param>
    /// <param name="allowedEffects">What the target may do with the data.</param>
    /// <returns>What the target did.</returns>
    public static DragDropEffects Run(DependencyObject source, object data, DragDropEffects allowedEffects)
    {
        DataObject dataObject = data as DataObject ?? new DataObject(data);

        try
        {
            return DragDrop.DoDragDrop(source, dataObject, allowedEffects);
        }
        finally
        {
            Empty(dataObject);
        }
    }

    // A data object cannot forget a format, but the text takes the place of the data.
    private static void Empty(DataObject dataObject)
    {
        foreach (string format in dataObject.GetFormats(autoConvert: false))
            dataObject.SetData(format, string.Empty);
    }
}
