using Nickelony.Toolkit.FileAssociation;

namespace TombLib.Updates;

/// <summary>
/// The part of the shell that the file types of the suite use: which program opens an extension for the current user, and the registration of a program for it.
/// </summary>
/// <remarks>
/// The implementation of the application writes below <c>HKEY_CURRENT_USER</c>; a test gives a stand-in, so it never touches the registry of the machine.
/// </remarks>
internal interface IFileAssociations
{
    /// <summary>
    /// Finds the program that opens files of an extension for the current user, as Windows resolves it: the choice that the user made in the settings first, then the registration.
    /// </summary>
    /// <param name="extension">The extension with its leading dot.</param>
    /// <returns>The program as the open command writes it, or <see langword="null"/> when none is associated or the registration cannot be read.</returns>
    string? GetAssociatedExecutablePath(string extension);

    /// <summary>
    /// Registers a program for an extension for the current user.
    /// </summary>
    /// <param name="request">What to register.</param>
    /// <returns>The result; a refusal is in it and is not thrown.</returns>
    FileAssociationResult Set(FileAssociationRequest request);
}
