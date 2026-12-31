using System;
using System.Reflection;

namespace TombLib.Workbench.AgentBridge.Reference;

/// <summary>
/// A service for a command catalog that is composed to be described and never run, such as the catalog of an <see cref="AgentToolReference"/>: the commands keep it to
/// run with, and every call of it throws.
/// </summary>
/// <remarks>
/// A tool composes its catalog for the reference without its window, its dialogs or its devices. Its command contributors take those services when they are made, and
/// making the descriptors reads none of them, so a service of this kind stands in for each one that only a run of a command would call.
/// </remarks>
public class DescribeOnlyService : DispatchProxy
{
    /// <summary>
    /// Creates a service that refuses every call.
    /// </summary>
    /// <typeparam name="TService">The interface of the service.</typeparam>
    /// <returns>The service.</returns>
    public static TService For<TService>()
        where TService : class
        => Create<TService, DescribeOnlyService>();

    /// <summary>
    /// Creates a service that refuses every call, for an interface that is known only at run time, such as a parameter of a command contributor that is made by reflection.
    /// </summary>
    /// <param name="serviceType">The interface of the service.</param>
    /// <returns>The service.</returns>
    public static object For(Type serviceType)
        => Create(serviceType, typeof(DescribeOnlyService));

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Always: the catalog is described and never run.</exception>
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        => throw new InvalidOperationException($"{targetMethod?.DeclaringType?.Name}.{targetMethod?.Name} was called on a command catalog that is composed to be described, never to run a command.");
}
