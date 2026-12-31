using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace TestSupport;

/// <summary>
/// Turns a dependency cycle through factory registrations into an exception that names the cycle. The container detects a cycle of constructors, but a factory resolves its
/// dependencies through the provider, so a cycle that passes a factory recurses until the stack guard of the container moves the resolution to another thread, which then waits
/// for the lock of the singleton that the first thread is building: the program hangs instead of failing.
/// </summary>
/// <remarks>
/// Every factory registration is replaced by one that runs the same factory and remembers, for the flow of the resolution, which registrations are being built by which provider.
/// A registration that is built again by the same provider while it is still being built is a cycle. The message lists the services of the factories on the cycle; the services
/// that the container builds by their constructors between them are not listed. Keyed registrations are left as they are.
/// </remarks>
internal static class FactoryCycleGuard
{
    private static readonly AsyncLocal<ImmutableStack<Building>?> s_building = new();

    /// <summary>Replaces the factory registrations of a service collection with ones that throw on a cycle. Call it after the last registration, before the provider is built.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection GuardFactoryCycles(this IServiceCollection services)
    {
        for (int i = 0; i < services.Count; i++)
        {
            ServiceDescriptor descriptor = services[i];

            if (descriptor.IsKeyedService || descriptor.ImplementationFactory is not { } factory)
                continue;

            services[i] = new ServiceDescriptor(descriptor.ServiceType, provider => Build(descriptor, factory, provider), descriptor.Lifetime);
        }

        return services;
    }

    private static object Build(ServiceDescriptor descriptor, Func<IServiceProvider, object> factory, IServiceProvider provider)
    {
        ImmutableStack<Building> building = s_building.Value ?? ImmutableStack<Building>.Empty;
        var entry = new Building(descriptor, provider);

        if (building.Contains(entry))
        {
            // The stack holds the newest entry first: the cycle is the part up to the earlier build of this registration, read from the oldest.
            string[] cycle = [.. building.TakeWhile(item => item != entry).Append(entry).Reverse().Select(static item => item.Descriptor.ServiceType.Name)];

            throw new InvalidOperationException("The factory registrations have a dependency cycle, which hangs the start: " + string.Join(" -> ", cycle) + " -> " + descriptor.ServiceType.Name);
        }

        s_building.Value = building.Push(entry);

        try
        {
            return factory(provider);
        }
        finally
        {
            s_building.Value = building;
        }
    }

    // A registration that a provider is building; the descriptor is compared by reference, so two registrations of one service type are two entries.
    private readonly record struct Building(ServiceDescriptor Descriptor, IServiceProvider Provider)
    {
        public bool Equals(Building other)
            => ReferenceEquals(Descriptor, other.Descriptor) && ReferenceEquals(Provider, other.Provider);

        public override int GetHashCode()
            => HashCode.Combine(RuntimeHelpers.GetHashCode(Descriptor), RuntimeHelpers.GetHashCode(Provider));
    }
}
