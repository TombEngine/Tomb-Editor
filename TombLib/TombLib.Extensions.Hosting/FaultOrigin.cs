using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Whose code an exception comes from, as its stack tells it.
/// </summary>
/// <param name="Extension">The extension whose fault it is, or <see langword="null"/>.</param>
/// <param name="IsProgram">Whether it is a fault of the program. When it is neither, only .NET and WPF had a part in it.</param>
/// <remarks>
/// The code nearest to the place where the exception was thrown decides, so a fault of the program stays one when an extension has called it. The one exception is what the program throws on purpose because it was called the wrong
/// way, such as with a name that does not exist: that is a fault of the extension that called.
/// </remarks>
public readonly record struct FaultOrigin(ExtensionManifest? Extension, bool IsProgram)
{
    // The keys that Microsoft signs .NET and WPF with.
    private static readonly HashSet<string> s_platformKeys = new(StringComparer.OrdinalIgnoreCase) { "b03f5f7f11d50a3a", "b77a5c561934e089", "31bf3856ad364e35", "cc7b13ffcd2ddd51", "7cec85d7bea7798e" };

    /// <summary>
    /// Finds out whose fault an exception is.
    /// </summary>
    /// <param name="exception">The exception, which was thrown.</param>
    /// <param name="catcher">The type of the program that called the extension and caught the exception, whose methods do not count, or <see langword="null"/>.</param>
    /// <param name="isStep">
    /// Tells the methods with which WPF does a step of its own, such as the layout of one element, or <see langword="null"/>. When everything inside such a step is of the platform, the program around it is not at fault: a list of
    /// the program lays out a row that an extension has described wrongly.
    /// </param>
    /// <returns>The origin.</returns>
    public static FaultOrigin Find(Exception exception, Type? catcher = null, Func<MethodBase, bool>? isStep = null)
    {
        MethodBase[] methods = [.. GetInnermostFirst(exception).SelectMany(GetMethods).Where(method => catcher is null || !IsWithin(method.DeclaringType, catcher))];

        // A method that was made while the program runs has no library that tells whose it is.
        (MethodBase Method, ExtensionManifest? Extension, bool IsProgram)[] calls = [.. methods.Select(static method => (method, GetExtension(method), IsOfProgram(method)))];

        ExtensionManifest? extension = calls.FirstOrDefault(static call => call.Extension is not null).Extension;
        (MethodBase? nearest, ExtensionManifest? nearestExtension, _) = calls.FirstOrDefault(static call => call.Extension is not null || call.IsProgram);

        if (nearest is null || (nearestExtension is null && isStep is not null && methods.TakeWhile(method => method != nearest).Any(isStep)))
            return default;

        return nearestExtension is null && !(extension is not null && IsRefusalOfCall(exception, methods, nearest))
            ? new(null, IsProgram: true)
            : new(extension, IsProgram: false);
    }

    // What was thrown first is at the bottom: an exception of a constructor, for example, comes wrapped in one of the reader of XAML.
    private static IEnumerable<Exception> GetInnermostFirst(Exception exception)
    {
        var chain = new List<Exception>();

        for (Exception? current = exception; current is not null; current = current.InnerException)
            chain.Add(current);

        return Enumerable.Reverse(chain);
    }

    private static IEnumerable<MethodBase> GetMethods(Exception exception)
        => new StackTrace(exception).GetFrames().Select(static frame => frame.GetMethod()).OfType<MethodBase>();

    // The compiler puts a lambda into a class inside the type.
    private static bool IsWithin(Type? type, Type outer)
        => type is not null && (type == outer || IsWithin(type.DeclaringType, outer));

    private static ExtensionManifest? GetExtension(MethodBase method)
        => (AssemblyLoadContext.GetLoadContext(method.Module.Assembly) as ExtensionLoadContext)?.Manifest;

    private static bool IsOfProgram(MethodBase method)
    {
        Assembly assembly = method.Module.Assembly;

        return !assembly.IsDynamic && AssemblyLoadContext.GetLoadContext(assembly) == AssemblyLoadContext.Default && !IsPlatform(assembly);
    }

    private static bool IsPlatform(Assembly assembly)
        => assembly.GetName().GetPublicKeyToken() is { Length: > 0 } key && s_platformKeys.Contains(Convert.ToHexString(key));

    // The program throws these itself. The same exception out of the depth of .NET, such as an index that a list does not have, is a mistake in the program.
    private static bool IsRefusalOfCall(Exception exception, MethodBase[] methods, MethodBase nearest)
        => exception.GetBaseException() is ArgumentException or InvalidOperationException or OperationCanceledException
            && methods.TakeWhile(method => method != nearest).All(static method => typeof(Exception).IsAssignableFrom(method.DeclaringType) || method.DeclaringType == typeof(CancellationToken));
}
