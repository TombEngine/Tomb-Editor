using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Makes the entry of an extension (<see cref="IExtension"/>) with the services that its constructor names.
/// </summary>
internal static class ExtensionEntry
{
    /// <summary>
    /// Makes the entry.
    /// </summary>
    /// <param name="assembly">The library of the extension.</param>
    /// <param name="services">The services that the extension can use.</param>
    /// <returns>The entry.</returns>
    /// <exception cref="InvalidDataException">The library does not have exactly one entry with one constructor, or a service is not there and the constructor cannot do without it.</exception>
    /// <remarks>This runs code of the extension, so any other exception can come out of it too.</remarks>
    public static IExtension Create(Assembly assembly, IServiceProvider services)
    {
        Type entry = ReadTypes(() => Find(assembly));
        ConstructorInfo[] constructors = entry.GetConstructors();

        if (constructors is not [var constructor])
            throw new InvalidDataException($"{entry.Name} has {constructors.Length} public constructors, and it needs exactly one.");

        return (IExtension)constructor.Invoke([.. ReadTypes(constructor.GetParameters).Select(parameter => GetService(parameter, services))]);
    }

    private static Type Find(Assembly assembly)
    {
        Type[] entries = assembly.GetExportedTypes()
            .Where(static type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IExtension)))
            .ToArray();

        return entries is [var entry]
            ? entry
            : throw new InvalidDataException($"{assembly.GetName().Name}.dll has {entries.Length} public classes that implement {nameof(IExtension)}, and it needs exactly one.");
    }

    // The runtime loads the types of other DLLs that a type names only when the type is read.
    private static T ReadTypes<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (FileNotFoundException exception) when (exception.FileName is { } library)
        {
            throw new InvalidDataException(
                $"The extension asks for a type of {new AssemblyName(library).Name}.dll, which is not in its folder. An extension that can also work with another one brings a copy of the DLL that the other one shares.",
                exception);
        }
        catch (TypeLoadException exception)
        {
            throw new InvalidDataException(
                $"The extension asks for {exception.TypeName}, which the loaded DLL does not have. It is another version of the DLL, or another extension shares one with the same name. {exception.Message}",
                exception);
        }
    }

    private static object? GetService(ParameterInfo parameter, IServiceProvider services)
    {
        if (services.GetService(parameter.ParameterType) is { } service)
            return service;

        if (parameter.HasDefaultValue)
            return parameter.DefaultValue;

        return new NullabilityInfoContext().Create(parameter).WriteState is NullabilityState.Nullable
            ? null
            : throw new InvalidDataException($"The extension asks for {parameter.ParameterType}, which neither the program nor an extension that it uses offers.");
    }
}
