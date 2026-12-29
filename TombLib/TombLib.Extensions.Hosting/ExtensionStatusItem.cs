namespace TombLib.Extensions.Hosting;

/// <summary>
/// An item of the status bar with the extension that shows it.
/// </summary>
/// <param name="Extension">The extension.</param>
/// <param name="Item">What it shows.</param>
public sealed record ExtensionStatusItem(RunningExtension Extension, StatusItem Item)
{
    /// <summary>Gets the id that the settings know the item by. An extension has one item, so it is the id of the extension.</summary>
    public string Id => Extension.Manifest.Id;
}
