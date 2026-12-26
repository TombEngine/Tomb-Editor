using System.Collections;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Documents;
using TombEditor.Selection;
using TombLib.LevelData;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace ViewRender;

/// <summary>
/// Makes the view model of a view the way a person would, with the least that it needs: the services of the host, the level of the host (Tomb Editor), and an empty instance of
/// every other type that has a constructor without parameters. A view model that needs more (a loaded wad, a running studio) is not made, and its view is drawn without data.
/// </summary>
internal static class ViewModels
{
    /// <summary>Gets or sets the services of the host.</summary>
    public static IServiceProvider? Services { get; set; }

    /// <summary>Tries to make a view model with its fullest constructor that the host can satisfy.</summary>
    /// <param name="type">The view model type.</param>
    /// <returns>The view model, or <see langword="null"/>.</returns>
    public static object? TryCreate(Type type)
    {
        foreach (ConstructorInfo constructor in type.GetConstructors().OrderByDescending(static constructor => constructor.GetParameters().Length))
        {
            if (!TryResolveAll(constructor.GetParameters(), out object?[] arguments))
            {
                Trace(type.Name + ": a parameter of " + string.Join(", ", constructor.GetParameters().Select(static parameter => parameter.ParameterType.Name)) + " cannot be made.");

                continue;
            }

            try
            {
                return constructor.Invoke(arguments);
            }
            catch (Exception exception) when (exception is TargetInvocationException or InvalidOperationException or NullReferenceException or ArgumentException)
            {
                // The next constructor, if any; a view model that none can make is left out.
                Trace(type.Name + ": the constructor threw " + exception.GetBaseException().Message);
            }
        }

        return null;
    }

    private static Level? OpenLevel
        => RenderHost.LevelServices?.GetService<ILevelDocument>()?.Level;

    private static void Trace(string message)
    {
        if (Environment.GetEnvironmentVariable("VIEWRENDER_TRACE") is { Length: > 0 })
            Console.Error.WriteLine("  view model: " + message);
    }

    private static bool TryResolveAll(ParameterInfo[] parameters, out object?[] arguments)
    {
        arguments = new object?[parameters.Length];

        for (int i = 0; i < parameters.Length; i++)
        {
            if (!TryResolve(parameters[i], out arguments[i]))
                return false;
        }

        return true;
    }

    private static bool TryResolve(ParameterInfo parameter, out object? value)
    {
        Type type = parameter.ParameterType;

        value = null;

        if (type == typeof(ISettings))
        {
            value = RenderHost.LevelServices?.GetService<ISettings>();

            return value is not null;
        }

        if (type == typeof(Level))
        {
            value = OpenLevel;

            return value is not null;
        }

        if (type == typeof(LevelSettings))
        {
            value = OpenLevel?.Settings;

            return value is not null;
        }

        if (type == typeof(ILocalizationService))
        {
            value = new LocalizationService();

            return true;
        }

        if (type == typeof(Room))
        {
            value = RenderHost.LevelServices?.GetService<ISelectionService>()?.Room;

            return value is not null;
        }

        if (typeof(PositionBasedObjectInstance).IsAssignableFrom(type) && type is { IsAbstract: false } && type.GetConstructor(Type.EmptyTypes) is not null)
            return TryMakeObject(type, out value);

        // The state is in the container of the level, the texts and the windows are in the one of the host.
        if ((RenderHost.LevelServices?.GetService(type) ?? Services?.GetService(type)) is { } service)
        {
            value = service;

            return true;
        }

        if (parameter.HasDefaultValue)
        {
            value = parameter.DefaultValue is DBNull ? null : parameter.DefaultValue;

            return true;
        }

        return TryMakeEmpty(type, out value);
    }

    // An object of the level (a camera, a sink, a sprite) sits in the selected room, as it would when a person opens its dialog.
    private static bool TryMakeObject(Type type, out object? value)
    {
        value = null;

        if (RenderHost.LevelServices?.GetService<ISelectionService>() is not { } selection || OpenLevel is not { } level)
            return false;

        try
        {
            var instance = (PositionBasedObjectInstance)(Activator.CreateInstance(type) ?? throw new InvalidOperationException("No instance."));

            _ = selection.Room.AddObject(level, instance);
            value = instance;

            return true;
        }
        catch (Exception exception) when (exception is TargetInvocationException or InvalidOperationException or NullReferenceException or ArgumentException)
        {
            Trace(type.Name + ": the object could not be added to the room: " + exception.GetBaseException().Message);

            return false;
        }
    }

    private static bool TryMakeEmpty(Type type, out object? value)
    {
        value = null;

        if (type == typeof(string))
        {
            value = string.Empty;

            return true;
        }

        if (type.IsValueType)
        {
            value = Activator.CreateInstance(type);

            return true;
        }

        if (type.IsArray)
        {
            value = Array.CreateInstance(type.GetElementType() ?? typeof(object), 0);

            return true;
        }

        if (type.IsGenericType && type.GetGenericArguments() is [Type element])
        {
            Type definition = type.GetGenericTypeDefinition();
            Type list = typeof(List<>).MakeGenericType(element);

            if (definition == typeof(List<>) || type.IsAssignableFrom(list) && type.IsInterface && typeof(IEnumerable).IsAssignableFrom(type))
            {
                value = Activator.CreateInstance(list);

                return true;
            }
        }

        if (type is { IsClass: true, IsAbstract: false } && type.GetConstructor(Type.EmptyTypes) is not null)
        {
            try
            {
                value = Activator.CreateInstance(type);

                return true;
            }
            catch (Exception exception) when (exception is TargetInvocationException or InvalidOperationException)
            {
                return false;
            }
        }

        return false;
    }
}
