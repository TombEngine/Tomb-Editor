using System;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// A service that a program gives to its extensions beside the ones that every program has.
/// </summary>
/// <param name="Type">The type that the constructor of an extension names, which is in the library of the program.</param>
/// <param name="GetFor">Gets the service for the extension with the name.</param>
public sealed record ExtensionService(Type Type, Func<string, object> GetFor)
{
    /// <summary>
    /// Names a service by its type. All extensions get the same one.
    /// </summary>
    /// <typeparam name="T">The type that the constructor of an extension names.</typeparam>
    /// <param name="instance">The service.</param>
    /// <returns>The service with its type.</returns>
    public static ExtensionService Create<T>(T instance)
        where T : class
        => new(typeof(T), _ => instance);

    /// <summary>
    /// Names a service by its type that each extension gets one of.
    /// </summary>
    /// <typeparam name="T">The type that the constructor of an extension names.</typeparam>
    /// <param name="create">Makes the service for the extension with the name, which the user sees.</param>
    /// <returns>The service with its type.</returns>
    public static ExtensionService CreateForEach<T>(Func<string, T> create)
        where T : class
        => new(typeof(T), create);
}
