namespace TombLib.Extensions;

/// <summary>
/// The entry of an extension. The DLL that the description file names for a program has exactly one public class that implements it.
/// </summary>
/// <remarks>
/// <para>
/// The class has exactly one public constructor. It names the services that the extension uses, and the program passes them in. Every program has <see cref="IProgram"/>, <see cref="IProgramCommands"/>,
/// <see cref="ICommandStates"/>, <see cref="IExtensionMessages"/>, <see cref="IExtensionLog"/>, <see cref="IExtensionQuestions"/>, <see cref="IExtensionStatusBar"/>, <see cref="IExtensionOptions"/>, <see cref="IExtensionTexts"/>, <see cref="IExtensionFiles"/> and
/// <see cref="IEngineCatalog"/>, and the library of a program, such as
/// <c>TombEditor.Extensions</c>, names the others. So a DLL that uses only this library can serve several programs.
/// <c>TombLib.Extensions.Wpf</c> has the windows, which are in every program, and the panels, which are not in TombIDE.
/// It can also name what another extension offers with <see cref="IExtensionRegistration.Share{T}"/>. A service that is not there ends the start, unless its parameter is nullable or has a
/// default: then the class gets <see langword="null"/> or the default. That is how an extension for several programs names what only some of them have. The DLL with the type has to be there all the same, so an extension that can also work with another one keeps a copy of
/// the shared DLL in its own folder.
/// </para>
/// <para>
/// This is the one interface of the extension libraries that extensions implement. It never gets a member without a body of its own, so a class for this version keeps working; more parts of the life of an
/// extension come as further interfaces that the class can have too. Only the program implements the other interfaces, and a later version can add members to them.
/// </para>
/// <para>Two records with lists are equal only when they hold the same list object, unless the record says otherwise.</para>
/// </remarks>
public interface IExtension
{
    /// <summary>
    /// Tells the program what the extension adds. The program calls it once, on the UI thread, before the main window opens. No file can be relied on yet.
    /// </summary>
    /// <param name="registration">Takes what the extension adds. It is of no use after the call.</param>
    /// <remarks>An exception ends the start of the extension: the program starts without it, turns it off and tells the user.</remarks>
    void Register(IExtensionRegistration registration);
}
