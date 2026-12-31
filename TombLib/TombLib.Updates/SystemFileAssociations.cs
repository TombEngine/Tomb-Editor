using Nickelony.Toolkit.FileAssociation;

namespace TombLib.Updates;

/// <summary>
/// The file associations of the current user in the operating system.
/// </summary>
internal sealed class SystemFileAssociations : IFileAssociations
{
    private readonly FileAssociationService _service = new();

    /// <inheritdoc/>
    public string? GetAssociatedExecutablePath(string extension)
        => _service.GetAssociatedExecutablePath(extension);

    /// <inheritdoc/>
    public FileAssociationResult Set(FileAssociationRequest request)
        => _service.Set(request);
}
