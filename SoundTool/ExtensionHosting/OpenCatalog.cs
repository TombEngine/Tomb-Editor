#nullable enable

using SoundTool.Extensions;
using SoundTool.ViewModels;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Tells the extensions about the catalog of the main window.
/// </summary>
/// <param name="viewModel">Holds the open catalog.</param>
public sealed class OpenCatalog(MainViewModel viewModel) : IOpenCatalog
{
    /// <inheritdoc />
    public string? FileName => viewModel.CurrentArchive;
}
