using System;

namespace TombLib.Extensions;

/// <summary>
/// Takes what an extension adds to the program.
/// Only the program implements it, and a later version can add members.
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
    /// <param name="service">The object.</param>
    /// <exception cref="ArgumentException">The type is no interface of the shared DLL, or the extension shares an object for it already.</exception>
    /// <remarks>
    /// <para>
    /// The version under <c>"uses"</c> is the one that stands in the description file of the giver. The same major version fits, from the minor version on that is asked for: 1.2 fits 1.2 and 1.5,
    /// and neither 1.1 nor 2.0. So the author of a giver raises the major version when a change of the shared DLL breaks the extensions that use it.
    /// </para>
    /// <para>
    /// A user does not start without its giver, unless it says <c>"optional": true</c>. Then its parameter is nullable, and it keeps a copy of the shared DLL in its own folder, which is used
    /// whenever it runs without the giver. Without the copy it fails then. When two extensions can also work with each other, only one of them gets the object of the other, because one has to start
    /// first.
    /// </para>
    /// <para>
    /// A call of the object belongs to the work that calls it. When a command of another extension calls it, what the object changes joins the undo step of that command, and in the work before a build
    /// it can change nothing either.
    /// </para>
    /// <para>
    /// The objects of an extension that fails while it starts are given to nobody. What a user has handed to the giver before it fails itself stays there, so a user calls the giver at the end of
    /// <see cref="IExtension.Register"/>, as in the example.
    /// </para>
    /// <para>
    /// The shared DLL needs a name that no other extension uses, best the id of the giver, as in <c>Someone.Exporter.Shared.dll</c>. Each giver has a shared DLL of its own: an extension cannot
    /// use two givers whose DLLs have the same name, and a giver cannot use another one whose DLL has the name of its own.
    /// </para>
    /// </remarks>
    /// <example>
    /// An exporter to which others add formats:
    /// <code>
    /// // Someone.Exporter.Shared.dll, in the folder of the exporter and as a copy in the folder of PlainText
    /// public interface IExportFormats
    /// {
    ///     void Add(string title, Func&lt;string, Task&gt; write);
    /// }
    ///
    /// // The exporter: "id": "Someone.Exporter", "version": "1.2", "shares": "Someone.Exporter.Shared.dll"
    /// public sealed class Exporter : IExtension, IExportFormats
    /// {
    ///     private readonly Dictionary&lt;string, Func&lt;string, Task&gt;&gt; _formats = [];
    ///
    ///     public void Add(string title, Func&lt;string, Task&gt; write) =&gt; _formats.Add(title, write);
    ///
    ///     public void Register(IExtensionRegistration registration)
    ///     {
    ///         registration.Share&lt;IExportFormats&gt;(this);
    ///         registration.Add(new ExtensionCommand("Export", "Export", _ =&gt; _formats["Plain text"]("Level.txt")));
    ///     }
    /// }
    ///
    /// // A user: "uses": [ { "id": "Someone.Exporter", "version": "1.2", "optional": true } ]
    /// public sealed class PlainText(IExportFormats? formats) : IExtension
    /// {
    ///     public void Register(IExtensionRegistration registration)
    ///     {
    ///         registration.Add(new ExtensionCommand("Write", "Write as plain text", _ =&gt; WriteAsync("Level.txt")));
    ///         formats?.Add("Plain text", WriteAsync);
    ///     }
    ///
    ///     private static Task WriteAsync(string file) =&gt; File.WriteAllTextAsync(file, "A level");
    /// }
    /// </code>
    /// </example>
    void Share<T>(T service)
        where T : class;
}
