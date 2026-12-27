using System;

namespace TombLib.Extensions;

/// <summary>
/// Takes what an extension adds to the program.
/// </summary>
public interface IExtensionRegistration
{
    /// <summary>
    /// Adds a command.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <exception cref="ArgumentException">The name is not valid, the title is empty, or the extension has a command of that name.</exception>
    void Add(ExtensionCommand command);

    /// <summary>
    /// Adds an option.
    /// </summary>
    /// <param name="option">The option.</param>
    /// <exception cref="ArgumentException">
    /// The name is not valid, the extension has an option of that name, the default is no value that the option can have, the switch of <see cref="ExtensionOption.EnabledBy"/> was not added
    /// before, or the section has no title.
    /// </exception>
    void Add(ExtensionOption option);

    /// <summary>
    /// Offers an object to the extensions that use this one. The interface is in a small DLL of its own, which <c>"shares"</c> names in the description file. The extensions that name this one
    /// under <c>"uses"</c> start after it and get the object by their constructor.
    /// </summary>
    /// <typeparam name="T">The interface, which the constructor of a user names.</typeparam>
    /// <param name="service">The object. Its code runs in this extension, whoever calls it.</param>
    /// <exception cref="ArgumentException">The type is no interface of the shared DLL, or the extension shares an object for it already.</exception>
    /// <remarks>
    /// The shared DLL needs a name that no other extension uses, best the id of the giver, as in <c>Someone.Exporter.Shared.dll</c>. Each giver has a shared DLL of its own: an extension cannot use
    /// two givers whose DLLs have the same name, and a giver cannot use another one whose DLL has the name of its own.
    /// </remarks>
    /// <example>
    /// An exporter to which others add formats:
    /// <code>
    /// // Someone.Exporter.Shared.dll
    /// public interface IExportFormats
    /// {
    ///     void Add(string title, Func&lt;string, Task&gt; write);
    /// }
    ///
    /// // The exporter: "version": "1.2", "shares": "Someone.Exporter.Shared.dll"
    /// registration.Share&lt;IExportFormats&gt;(_formats);
    ///
    /// // A user: "uses": [ { "id": "Someone.Exporter", "version": "1.2", "optional": true } ]
    /// public sealed class Entry(IExportFormats? formats) : IExtension
    /// {
    ///     public void Register(IExtensionRegistration registration) =&gt; formats?.Add("Plain text", WriteAsync);
    /// }
    /// </code>
    /// </example>
    void Share<T>(T service)
        where T : class;
}
