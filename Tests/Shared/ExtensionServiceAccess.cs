using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using TombLib.Extensions.Hosting;

namespace TestSupport;

/// <summary>
/// Gets the services of an extension without an extension in a folder.
/// </summary>
internal static class ExtensionServiceAccess
{
    /// <summary>Makes the description of an extension with an id of its own for each name.</summary>
    /// <param name="name">The name that the user sees.</param>
    /// <returns>The description.</returns>
    public static ExtensionManifest Describe(string name)
        => new("test." + name.ToLowerInvariant(), name, "1.0.0", string.Empty, string.Empty, name + ".dll");

    /// <summary>Gets a service as an extension with the name gets it.</summary>
    /// <typeparam name="T">The type of the service.</typeparam>
    /// <param name="services">The services of the program.</param>
    /// <param name="extension">The name of the extension.</param>
    /// <returns>The service.</returns>
    public static T GetForExtension<T>(this IServiceProvider services, string extension = "Test")
        where T : class
        => (T)services.GetServices<ExtensionService>().Single(static service => service.Type == typeof(T)).GetFor(Describe(extension));
}
