using System;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// A service that a program gives to its extensions beside the ones that every program has.
/// </summary>
/// <param name="Type">The type that the constructor of an extension names, which is in the library of the program.</param>
/// <param name="Instance">The service.</param>
public sealed record ExtensionService(Type Type, object Instance)
{
    /// <summary>
    /// Names a service by its type.
    /// </summary>
    /// <typeparam name="T">The type that the constructor of an extension names.</typeparam>
    /// <param name="instance">The service.</param>
    /// <returns>The service with its type.</returns>
    public static ExtensionService Create<T>(T instance)
        where T : class
        => new(typeof(T), instance);
}
