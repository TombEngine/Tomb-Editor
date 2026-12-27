using System;
using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// The services that the editor gives to extensions. It is apart from the container of the editor, so an extension gets what the library of the extensions names and nothing else.
/// </summary>
/// <param name="openLevel">Tells about the open level.</param>
public sealed class ExtensionServices(IOpenLevel openLevel) : IServiceProvider
{
    /// <inheritdoc />
    public object? GetService(Type serviceType)
        => serviceType == typeof(IOpenLevel) ? openLevel : null;
}
